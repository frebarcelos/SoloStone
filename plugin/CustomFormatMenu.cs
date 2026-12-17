using System;
using System.Collections.Generic;
using System.Linq;

// Options > SoloStone Options > Custom Format (#221): the menu's state, rules and text. Client-free, so the ci suites test it;
// NativeProfileMenu only draws what this says (the formats page and the editor page) and calls back here.
internal static class CustomFormatMenu
{
    internal const int FormatsPerPage = 5;
    internal const string OptionsId = "options.custom-format", OptionsObject = "SoloStoneCustomFormatOption";

    internal static IReadOnlyList<CustomFormatDefinition> Formats => CustomFormats.Store.Formats;
    internal static string ActiveId => CustomFormats.Store.ActiveId;
    internal static bool CanAdd => Formats.Count < CustomFormatStore.MaxFormats;

    // Formats page paging: page 0 holds "Off" and the first formats.
    internal static int Pages => Math.Max(1, (Formats.Count + 1 + FormatsPerPage - 1) / FormatsPerPage);
    internal static int ClampPage(int page) => Math.Max(0, Math.Min(page, Pages - 1));
    // The choice rows of a page: null stands for "Off".
    internal static IReadOnlyList<CustomFormatDefinition> PageRows(int page) =>
        new CustomFormatDefinition[] { null }.Concat(Formats).Skip(ClampPage(page) * FormatsPerPage).Take(FormatsPerPage).ToArray();
    // In manage mode the rows are the formats only.
    internal static IReadOnlyList<CustomFormatDefinition> ManageRows(int page) =>
        Formats.Skip(Math.Max(0, page) * FormatsPerPage).Take(FormatsPerPage).ToArray();
    internal static int ManagePages => Math.Max(1, (Formats.Count + FormatsPerPage - 1) / FormatsPerPage);

    // Throws with a message the menu shows when the format cannot be applied (it then stays as it was).
    internal static void Choose(string id) => CustomFormats.Activate(id);
    internal static void Delete(string id) => CustomFormats.Change(store => store.Delete(id));

    internal static string OptionsLabel() => LocalUiText.Format("format.options", "Custom Format: {0}",
        CustomFormats.Store.Active?.Name ?? LocalUiText.Get("format.off", "Off"));
    internal static string Title(CustomFormatDefinition format) => format == null ? LocalUiText.Get("format.off.row", "Off — Wild plays as usual")
        : LocalUiText.Format("format.row", "{0} — {1} sets", format.Name, format.SetIds.Count);

    // One line under the list: which format applies and whether it has opponents.
    internal static string Status()
    {
        if (CustomFormats.Problem != null) return LocalUiText.Format("format.status.problem", "Not applied: {0}", CustomFormats.Problem);
        var active = CustomFormats.Store.Active;
        if (active == null) return LocalUiText.Get("format.status.off", "No custom format: Wild plays as usual.");
        if (NpcWorldRuntime.CustomCasual == null)
            return LocalUiText.Format("format.status.no-opponents", "No AI opponent fits \"{0}\" yet: matches will not start.", active.Name);
        return LocalUiText.Format("format.status.on", "\"{0}\" applies to Wild Casual: {1} AI opponent decks fit.", active.Name, NpcWorldRuntime.CustomFormatDecks);
    }

    internal static string SetLabel(CustomFormatSetInfo set) => set.Name != null
        ? LocalUiText.Format("format.set", "{0} ({1} cards)", set.Name, set.SupportedCards)
        : LocalUiText.Format("format.set.unnamed", "Set {0}: {1}… ({2} cards)", set.SetId, set.SampleCardIds.FirstOrDefault() ?? "?", set.SupportedCards);
}

// The editor page's working copy of one format. Nothing is saved until Save.
internal sealed class CustomFormatDraft
{
    internal const int SetsPerPage = 8;
    private readonly SortedSet<int> sets;

    internal string Id { get; }              // null: a new format
    internal string Name { get; set; }
    internal int Page { get; private set; }
    internal bool IsNew => Id == null;

    internal CustomFormatDraft(CustomFormatDefinition source = null)
    {
        Id = source?.Id;
        Name = source?.Name ?? LocalUiText.Get("format.new-name", "My format");
        // A saved set that is no longer offered is kept: the format keeps it until the player unticks it.
        sets = new SortedSet<int>(source?.SetIds ?? Enumerable.Empty<int>());
    }

    internal static CustomFormatDraft Edit(string id) =>
        new CustomFormatDraft(CustomFormats.Store.Find(id) ?? throw new InvalidOperationException("No custom format " + id + "."));

    internal static IReadOnlyList<CustomFormatSetInfo> Choices => CustomFormatSets.Available;
    internal int Pages => Math.Max(1, (Choices.Count + SetsPerPage - 1) / SetsPerPage);
    internal IReadOnlyList<CustomFormatSetInfo> PageSets => Choices.Skip(Page * SetsPerPage).Take(SetsPerPage).ToArray();
    internal bool HasPrevious => Page > 0;
    internal bool HasNext => Page < Pages - 1;
    internal void Previous() { if (HasPrevious) Page--; }
    internal void Next() { if (HasNext) Page++; }

    internal IReadOnlyList<int> Sets => sets.ToArray();
    internal bool Has(int set) => sets.Contains(set);
    internal void Set(int set, bool on) { if (on) sets.Add(set); else sets.Remove(set); }
    internal void SelectAll() { foreach (var set in Choices) sets.Add(set.SetId); }
    internal void Clear() => sets.Clear();

    // Why Save would refuse, else null.
    internal string Refusal()
    {
        string name = Name?.Trim();
        if (string.IsNullOrEmpty(name)) return LocalUiText.Get("format.refuse.name", "Give the format a name.");
        if (name.Length > CustomFormatDefinition.MaxNameLength) return LocalUiText.Get("format.refuse.long", "The name is too long.");
        if (sets.Count == 0) return LocalUiText.Get("format.refuse.sets", "Choose at least one card set.");
        return null;
    }

    // The line under the set list: how many sets are chosen and how many AI decks they would leave.
    internal string Preview()
    {
        var fit = sets.Count == 0 ? null : NpcWorldRuntime.CountFitting(new WildFormatRestriction("draft", Name, sets));
        if (fit == null) return LocalUiText.Format("format.preview.sets", "{0} sets chosen.", sets.Count);
        return fit.Value.Classes < 2
            ? LocalUiText.Format("format.preview.few", "{0} sets chosen. {1} AI decks fit: too few to play (two classes needed).", sets.Count, fit.Value.Decks)
            : LocalUiText.Format("format.preview.fit", "{0} sets chosen. {1} AI decks in {2} classes fit.", sets.Count, fit.Value.Decks, fit.Value.Classes);
    }

    // Saves the draft (new or edited) and re-applies the active format; throws with the reason when it cannot.
    internal CustomFormatDefinition Save()
    {
        string refusal = Refusal();
        if (refusal != null) throw new InvalidOperationException(refusal);
        string name = Name.Trim();
        return CustomFormats.Change(store => IsNew ? store.Create(name, sets) : store.Update(Id, name, sets));
    }
}
