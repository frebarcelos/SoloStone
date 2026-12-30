using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// Custom formats (#221): player-defined formats that allow only chosen card sets, played as Wild Casual against the AI.
// Client-free on purpose: the plugin and the ci suites compile this same file. docs/CUSTOM-FORMATS.md explains the design.
//
// Two axes stay separate. SetIds says which cards a format allows; Balance says which version of the card rules it plays.
// Only "current" (the engine's definitions as installed) exists today; a historical balance needs its own definitions
// and is refused until one is added, never approximated.
public sealed class CustomFormatDefinition
{
    public const string CurrentBalance = "current";
    public static readonly IReadOnlyList<string> KnownBalances = Array.AsReadOnly(new[] { CurrentBalance });
    public const int MaxNameLength = 60, MaxIdLength = 40;

    public string Id { get; }
    public string Name { get; }
    public string Balance { get; }
    public IReadOnlyList<int> SetIds { get; }

    public CustomFormatDefinition(string id, string name, IEnumerable<int> setIds, string balance = CurrentBalance)
    {
        if (!ValidId(id)) throw new InvalidDataException("Custom format id must be 1-" + MaxIdLength + " characters of a-z, 0-9 and '-': " + id);
        name = name?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > MaxNameLength || name.Any(char.IsControl))
            throw new InvalidDataException("Custom format name must be 1-" + MaxNameLength + " printable characters: " + id);
        if (!KnownBalances.Contains(balance ?? CurrentBalance, StringComparer.Ordinal))
            throw new InvalidDataException("Unknown balance \"" + balance + "\" in custom format " + id + "; known: " + string.Join(", ", KnownBalances) + ".");
        var sets = (setIds ?? Enumerable.Empty<int>()).Distinct().OrderBy(set => set).ToArray();
        if (sets.Length == 0 || sets.Any(set => set <= 0)) throw new InvalidDataException("Custom format " + id + " needs at least one card set.");
        Id = id; Name = name; Balance = balance ?? CurrentBalance; SetIds = Array.AsReadOnly(sets);
    }

    public WildFormatRestriction ToRestriction() => new WildFormatRestriction(Id, Name, SetIds);

    internal static bool ValidId(string id) => !string.IsNullOrEmpty(id) && id.Length <= MaxIdLength
        && id.All(c => c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '-') && id[0] != '-';
}

// The saved formats and which one is active. Pure data: parsing, editing and writing never touch the engine, except that
// set names resolve through CustomFormatSets (a name the engine does not know is refused; a number is taken as a set ID).
public sealed class CustomFormatStore
{
    public const int SchemaVersion = 1, MaxFormats = 64;
    public const string FileName = "custom-formats.json";
    private readonly List<CustomFormatDefinition> formats = new List<CustomFormatDefinition>();

    public IReadOnlyList<CustomFormatDefinition> Formats => formats.AsReadOnly();
    public string ActiveId { get; private set; }
    public CustomFormatDefinition Active => Find(ActiveId);
    public CustomFormatDefinition Find(string id) => id == null ? null : formats.FirstOrDefault(f => f.Id == id);

    public CustomFormatDefinition Create(string name, IEnumerable<int> setIds, string balance = CustomFormatDefinition.CurrentBalance)
    {
        if (formats.Count >= MaxFormats) throw new InvalidOperationException("At most " + MaxFormats + " custom formats.");
        var format = new CustomFormatDefinition(UniqueId(name), name, setIds, balance);
        formats.Add(format);
        return format;
    }

    public CustomFormatDefinition Update(string id, string name = null, IEnumerable<int> setIds = null, string balance = null)
    {
        int index = formats.FindIndex(f => f.Id == id);
        if (index < 0) throw new InvalidOperationException("No custom format " + id + ".");
        var old = formats[index];
        var next = new CustomFormatDefinition(id, name ?? old.Name, setIds ?? old.SetIds, balance ?? old.Balance);
        formats[index] = next;
        return next;
    }

    public bool Delete(string id)
    {
        int removed = formats.RemoveAll(f => f.Id == id);
        if (removed != 0 && ActiveId == id) ActiveId = null;
        return removed != 0;
    }

    // Null clears the active format: Wild plays as usual.
    public void SetActive(string id)
    {
        if (id != null && Find(id) == null) throw new InvalidOperationException("No custom format " + id + ".");
        ActiveId = id;
    }

    // An independent copy (formats are immutable), so an edit can be rolled back.
    public CustomFormatStore Copy()
    {
        var copy = new CustomFormatStore { ActiveId = ActiveId };
        copy.formats.AddRange(formats);
        return copy;
    }

    private string UniqueId(string name)
    {
        var slug = new StringBuilder();
        foreach (char c in (name ?? "").Trim().ToLowerInvariant())
        {
            if (c >= 'a' && c <= 'z' || c >= '0' && c <= '9') slug.Append(c);
            else if (slug.Length != 0 && slug[slug.Length - 1] != '-') slug.Append('-');
        }
        string stem = slug.ToString().Trim('-');
        if (stem.Length == 0) stem = "format";
        if (stem.Length > CustomFormatDefinition.MaxIdLength - 4) stem = stem.Substring(0, CustomFormatDefinition.MaxIdLength - 4).TrimEnd('-');
        string id = stem;
        for (int n = 2; Find(id) != null; n++) id = stem + "-" + n.ToString(CultureInfo.InvariantCulture);
        return id;
    }

    // ---- JSON ----------------------------------------------------------------------------------------------------------
    // { "schemaVersion": 1, "active": "id" | null,
    //   "formats": [ { "id": "...", "name": "...", "balance": "current", "sets": ["EXPERT1", "NAXX", 1809, ...] } ] }

    public static CustomFormatStore Parse(string json, Func<string, object> parser)
    {
        if (parser == null) throw new ArgumentNullException(nameof(parser));
        var root = parser(json) as IDictionary<string, object> ?? throw new InvalidDataException("Custom formats file must be a JSON object.");
        if (!(Field(root, "schemaVersion") is long schema) || schema != SchemaVersion)
            throw new InvalidDataException("Custom formats file needs \"schemaVersion\": " + SchemaVersion + ".");
        var store = new CustomFormatStore();
        var rows = Field(root, "formats");
        if (rows != null && !(rows is IList)) throw new InvalidDataException("\"formats\" must be an array.");
        foreach (object item in (IList)rows ?? new object[0])
        {
            var row = item as IDictionary<string, object> ?? throw new InvalidDataException("Each custom format must be an object.");
            string id = Text(row, "id");
            if (store.Find(id) != null) throw new InvalidDataException("Duplicate custom format id " + id + ".");
            if (!(Field(row, "sets") is IList sets)) throw new InvalidDataException("Custom format " + id + " needs a \"sets\" array.");
            var ids = new List<int>();
            foreach (object token in sets)
            {
                int? set = token is long number && number > 0 && number <= int.MaxValue ? (int)number
                    : token is string text ? CustomFormatSets.Resolve(text) : null;
                if (set == null) throw new InvalidDataException("Unknown card set " + Describe(token) + " in custom format " + id + ".");
                ids.Add(set.Value);
            }
            if (store.formats.Count >= MaxFormats) throw new InvalidDataException("At most " + MaxFormats + " custom formats.");
            store.formats.Add(new CustomFormatDefinition(id, Text(row, "name") ?? id, ids, Text(row, "balance") ?? CustomFormatDefinition.CurrentBalance));
        }
        string active = Text(root, "active");
        if (active != null && store.Find(active) == null) throw new InvalidDataException("Active custom format " + active + " is not defined.");
        store.ActiveId = active;
        return store;
    }

    public string ToJson()
    {
        var text = new StringBuilder();
        text.Append("{\n  \"schemaVersion\": ").Append(SchemaVersion).Append(",\n  \"active\": ")
            .Append(ActiveId == null ? "null" : Quote(ActiveId)).Append(",\n  \"formats\": [");
        for (int i = 0; i < formats.Count; i++)
        {
            var f = formats[i];
            text.Append(i == 0 ? "\n" : ",\n").Append("    {\n      \"id\": ").Append(Quote(f.Id))
                .Append(",\n      \"name\": ").Append(Quote(f.Name))
                .Append(",\n      \"balance\": ").Append(Quote(f.Balance))
                .Append(",\n      \"sets\": [").Append(string.Join(", ", f.SetIds.Select(CustomFormatSets.Token))).Append("]\n    }");
        }
        text.Append(formats.Count == 0 ? "]\n}\n" : "\n  ]\n}\n");
        return text.ToString();
    }

    // A missing file is an empty store. A malformed one throws: the caller keeps Wild as usual and reports why.
    public static CustomFormatStore Load(string path, Func<string, object> parser) =>
        File.Exists(path) ? Parse(File.ReadAllText(path, Encoding.UTF8), parser) : new CustomFormatStore();

    // Written beside the target and moved over it, so a crash leaves the old file or the new one, never half of one.
    public void Save(string path)
    {
        string temp = path + ".tmp";
        File.WriteAllText(temp, ToJson(), new UTF8Encoding(false));
        // A scanner or sync client can hold the old file for a moment right after it was written (the menu saves on every
        // click): a short retry, then the error, with the temp file removed.
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
                return;
            }
            catch (IOException) when (attempt < SaveAttempts) { Thread.Sleep(50 * attempt); }
            catch { try { File.Delete(temp); } catch (IOException) { } catch (UnauthorizedAccessException) { } throw; }
        }
    }

    private const int SaveAttempts = 5;

    private static object Field(IDictionary<string, object> row, string key) => row.TryGetValue(key, out object value) ? value : null;
    private static string Text(IDictionary<string, object> row, string key)
    {
        object value = Field(row, key);
        if (value == null) return null;
        return value as string ?? throw new InvalidDataException("Expected a string for \"" + key + "\".");
    }
    private static string Describe(object token) => token is string text ? "\"" + text + "\"" : Convert.ToString(token, CultureInfo.InvariantCulture);
    internal static string Quote(string value)
    {
        var text = new StringBuilder("\"");
        foreach (char c in value)
        {
            if (c == '"' || c == '\\') text.Append('\\').Append(c);
            else if (c < 0x20) text.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
            else text.Append(c);
        }
        return text.Append('"').ToString();
    }
}

public sealed class CustomFormatSetInfo
{
    public int SetId { get; }
    public string Name { get; }
    public int SupportedCards { get; }
    public IReadOnlyList<string> SampleCardIds { get; }
    internal CustomFormatSetInfo(int setId, string name, int supported, IEnumerable<string> samples)
    { SetId = setId; Name = name; SupportedCards = supported; SampleCardIds = Array.AsReadOnly(samples.ToArray()); }
}

// The card sets a custom format may choose: every set holding at least one collectible card that Wild admits (and so
// that the engine implements). Tokens and generated cards are never listed and never needed: they are not deck cards,
// and effects that create a specific card keep creating it whatever the format.
public static class CustomFormatSets
{
    private static readonly Lazy<IReadOnlyList<CustomFormatSetInfo>> available = new Lazy<IReadOnlyList<CustomFormatSetInfo>>(() =>
        Array.AsReadOnly(Cards.All.Where(card => card.Collectible && LocalDecks.IsLegalWildCard(card.Id))
            .GroupBy(card => (int)card.Set).OrderBy(group => group.Key)
            .Select(group => new CustomFormatSetInfo(group.Key, Name(group.Key), group.Count(),
                group.OrderBy(card => card.Id, StringComparer.Ordinal).Take(3).Select(card => card.Id)))
            .ToArray()));
    private static readonly Lazy<IReadOnlyDictionary<string, int>> metaNames = new Lazy<IReadOnlyDictionary<string, int>>(() =>
    {
        try { return OfflinePoolPolicy.Load().MetaSetIds; }
        catch (Exception error) when (!(error is OutOfMemoryException)) { return new Dictionary<string, int>(); }
    });

    public static IReadOnlyList<CustomFormatSetInfo> Available => available.Value;
    public static bool IsAvailable(int setId) => Available.Any(set => set.SetId == setId);

    // Engine enum names first, then the names the installed metas use; otherwise null.
    public static string Name(int setId)
    {
        if (Enum.IsDefined(typeof(CardSet), setId)) return ((CardSet)setId).ToString();
        foreach (var pair in metaNames.Value) if (pair.Value == setId) return pair.Key;
        return null;
    }

    // A set name (any case) or a positive set ID.
    public static int? Resolve(string token)
    {
        token = token?.Trim();
        if (string.IsNullOrEmpty(token)) return null;
        if (token.All(char.IsDigit))
            return int.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out int id) && id > 0 ? id : (int?)null;
        foreach (string name in Enum.GetNames(typeof(CardSet)))
            if (string.Equals(name, token, StringComparison.OrdinalIgnoreCase)) return (int)Enum.Parse(typeof(CardSet), name);
        foreach (var pair in metaNames.Value)
            if (string.Equals(pair.Key, token, StringComparison.OrdinalIgnoreCase)) return pair.Value;
        return null;
    }

    // How a set is written to the file: its name when it has one, else its number.
    internal static string Token(int setId)
    {
        string name = Name(setId);
        return name != null ? CustomFormatStore.Quote(name) : setId.ToString(CultureInfo.InvariantCulture);
    }

    // The reference list written beside the formats file (never read back): one line per available set.
    public static string Describe()
    {
        var text = new StringBuilder("# Card sets a SoloStone custom format can allow (generated from this installation; not read back).\n");
        text.Append("# Use the name (or the number when there is no name) in \"sets\" of custom-formats.json.\n");
        text.Append("# set-id\tname\tsupported-collectible-cards\texample-card-ids\n");
        foreach (var set in Available)
            text.Append(set.SetId.ToString(CultureInfo.InvariantCulture)).Append('\t').Append(set.Name ?? "-").Append('\t')
                .Append(set.SupportedCards.ToString(CultureInfo.InvariantCulture)).Append('\t').Append(string.Join(" ", set.SampleCardIds)).Append('\n');
        return text.ToString();
    }
}

// Process-wide state: the store, the file it came from and the restriction now applied to Wild play.
public static class CustomFormats
{
    public const string SetsFileName = "custom-formats.sets.txt";
    private static readonly object gate = new object();
    public static CustomFormatStore Store { get; private set; } = new CustomFormatStore();
    public static string StorePath { get; private set; }
    public static Func<string, object> Parser { get; set; }
    // Why the configured active format is not applied (bad file, unsupported set), else null.
    public static string Problem { get; private set; }
    // The line the last apply produced (which format, how many opponents, or why none): the menu shows it.
    public static string Status { get; private set; }
    public static WildFormatRestriction Active => LocalDecks.ActiveWildRestriction;

    // Startup: reads <directory>/custom-formats.json (an empty template is written when missing), writes the set reference
    // beside it, and applies the active format. Never throws: a problem leaves Wild as usual and is returned for the log.
    public static string Initialize(string directory, Func<string, object> parser, Action<string> log = null)
    {
        lock (gate)
        {
            Parser = parser;
            StorePath = Path.Combine(directory, CustomFormatStore.FileName);
            try
            {
                Directory.CreateDirectory(directory);
                try { File.WriteAllText(Path.Combine(directory, SetsFileName), CustomFormatSets.Describe(), new UTF8Encoding(false)); }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException) { log?.Invoke("custom formats: set list not written: " + error.Message); }
                if (!File.Exists(StorePath)) new CustomFormatStore().Save(StorePath);
                Store = CustomFormatStore.Load(StorePath, parser);
            }
            catch (Exception error) when (!(error is OutOfMemoryException))
            {
                Store = new CustomFormatStore();
                return Fail("custom formats file not used (Wild plays as usual): " + error.Message);
            }
            return ApplyLocked();
        }
    }

    // Applies an already loaded store (tests, and Initialize). Returns the log line.
    public static string Use(CustomFormatStore store)
    {
        lock (gate) { Store = store ?? new CustomFormatStore(); return ApplyLocked(); }
    }

    // Switches the active format (null: none), saves the file when there is one, and applies it. Throws on refusal.
    public static string Activate(string id)
    {
        lock (gate)
        {
            Change(store => { store.SetActive(id); return 0; });
            return Status;
        }
    }

    // Saves edits made through Store (Create/Update/Delete) and re-applies the active format.
    public static string SaveAndApply()
    {
        lock (gate)
        {
            if (Store.Active != null) Check(Store.Active);
            if (StorePath != null) Store.Save(StorePath);
            return ApplyLocked();
        }
    }

    // One edit from the menu: applied to the store, checked, saved and applied together. If any step fails, the store goes back
    // to what it was (the file is written last, so it still holds the old formats) and the error reaches the caller.
    public static T Change<T>(Func<CustomFormatStore, T> edit)
    {
        lock (gate)
        {
            var before = Store.Copy();
            try
            {
                T result = edit(Store);
                // Only what this edit made or changed, and the active format, are checked: a format the file already held with a set
                // no longer offered must stay deletable from the menu.
                foreach (var format in Store.Formats)
                {
                    var old = before.Find(format.Id);
                    if (old == null || !old.SetIds.SequenceEqual(format.SetIds) || format.Id == Store.ActiveId) Check(format);
                }
                if (StorePath != null) Store.Save(StorePath);
                ApplyLocked();
                return result;
            }
            catch
            {
                Store = before;
                ApplyLocked();
                throw;
            }
        }
    }

    // Every chosen set must hold supported cards: a set with none would silently allow nothing.
    public static void Check(CustomFormatDefinition format)
    {
        var missing = format.SetIds.Where(set => !CustomFormatSets.IsAvailable(set)).ToArray();
        if (missing.Length != 0)
            throw new InvalidOperationException("Custom format " + format.Id + " names card sets with no supported cards: "
                + string.Join(", ", missing.Select(set => CustomFormatSets.Name(set) ?? set.ToString(CultureInfo.InvariantCulture))) + ".");
    }

    // Why a Wild match cannot start under this format, else null (LocalLadder asks before anything is staged). Ranked Wild and
    // rematches keep the full Wild rules, so a format plays Casual only; the player's deck (sideboards too) must fit it, and
    // there must be an opponent that fits it: never a fallback to an ordinary Wild or Standard opponent.
    public static string StartRefusal(WildFormatRestriction format, LocalDeck playerDeck, bool casual, bool opponents, string opponentsReason)
    {
        if (format == null) return null;
        if (!casual) return "Custom format \"" + format.Name + "\" plays in Wild Casual only; ranked Wild and rematches keep the full Wild rules.";
        if (playerDeck == null) return "The selected deck could not be checked against the custom format \"" + format.Name + "\".";
        string bad = format.FirstViolation(playerDeck);
        if (bad != null) return "This deck is not legal in the custom format \"" + format.Name + "\": " + CardLabel(bad) + ".";
        if (!opponents) return "No AI opponent fits the custom format \"" + format.Name + "\": " + (opponentsReason ?? "no opponent catalog") + ".";
        return null;
    }

    private static string CardLabel(string id)
    {
        try
        {
            var card = Cards.FromId(id);
            if (card == null) return id;
            int set = (int)card.Set;
            return card.Name + " (" + id + ", set " + (CustomFormatSets.Name(set) ?? set.ToString(CultureInfo.InvariantCulture)) + ")";
        }
        catch (KeyNotFoundException) { return id; }
    }

    private static string ApplyLocked()
    {
        var format = Store.Active;
        if (format != null)
        {
            try { Check(format); }
            catch (InvalidOperationException error)
            {
                LocalDecks.ActiveWildRestriction = null;
                NpcWorldRuntime.ApplyWildRestriction(null);
                return Fail(error.Message + " Wild plays as usual.");
            }
        }
        Problem = null;
        var restriction = format?.ToRestriction();
        LocalDecks.ActiveWildRestriction = restriction;
        return Status = NpcWorldRuntime.ApplyWildRestriction(restriction);
    }

    private static string Fail(string message)
    {
        Problem = Status = message;
        LocalDecks.ActiveWildRestriction = null;
        NpcWorldRuntime.ApplyWildRestriction(null);
        return message;
    }
}
