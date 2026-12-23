using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Runtime.Serialization;
using System.Text;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;

namespace SabberStoneCore.Model
{
    /// <summary>Immutable membership and metadata, independent of registration order and Game state.</summary>
    public sealed class OfflinePoolManifest
    {
        private static readonly Lazy<OfflinePoolManifest> InstalledCache =
            new Lazy<OfflinePoolManifest>(() => OfflinePoolPolicy.Load().BuildManifest());
        internal static OfflinePoolManifest Installed => InstalledCache.Value;

        public const int CurrentSchemaVersion = 1;
        public const string CurrentSamplingVersion = "partial-fisher-yates/1";
        public int SchemaVersion => CurrentSchemaVersion;
        public string PolicyVersion { get; }
        public string SamplingVersion { get; }
        public IReadOnlyList<string> Sets { get; }
        [field: NonSerialized] public int NewestSetId { get; }
        public IReadOnlyList<string> PackEligibleSets => Array.AsReadOnly(Sets.Where(s => s != "CORE").ToArray());
        public IReadOnlyList<OfflinePoolPolicy.Member> Standard { get; }
        public IReadOnlyList<OfflinePoolPolicy.Member> Past { get; }
        public string CatalogDigest { get; }
        public string Hash { get; }

        /// <summary>A later Classic era generates as its time did: the retail generation bans (Old Gods, C'Thun and its
        /// followers, 2024 on) do not apply.</summary>
        internal bool HistoricGeneration => Loader.HistoricEras.FromPolicy(PolicyVersion) != ClassicEra.Launch;

        internal static Card Definition(OfflinePoolPolicy.Member member)
        {
            var card = Cards.FromId(member.CardId);
            if (member.Scope != "Past" || member.Type != "SPELL" ||
                !member.Tags.TryGetValue((int)GameTag.SPELL_SCHOOL, out int school) || card[GameTag.SPELL_SCHOOL] == school)
                return card;
            // Generated historical spells need current schools without changing frozen legacy definitions.
            var qualified = card.Clone();
            qualified.Tags[GameTag.SPELL_SCHOOL] = school;
            return qualified;
        }

        /// <summary>The card a pool member plays in this manifest's matches: a later Classic era plays its own printings.</summary>
        internal Card MemberCard(OfflinePoolPolicy.Member member) =>
            Loader.HistoricEras.Variant(Definition(member), Loader.HistoricEras.FromPolicy(PolicyVersion));

        private static readonly Lazy<OfflinePoolManifest> ClassicCache = new Lazy<OfflinePoolManifest>(() =>
            new OfflinePoolManifest(Cards.All.Where(c => Cards.IsFormatLegal(c, FormatType.FT_CLASSIC)).OrderBy(c => c.AssetId).ToArray(),
                "classic-v2", new[] { "VANILLA" }, (int)CardSet.VANILLA,
                Cards.All.Where(c => Loader.ClassicMatchCatalog.Contains(c.Id)).OrderBy(c => c.AssetId)));
        internal static OfflinePoolManifest Classic => ClassicCache.Value;

        // Classic through The League of Explorers: the Classic printings plus Naxx, GvG, BRM, TGT and LOE, each member as the
        // era plays it, so cost buckets and the catalog digest follow the November 2015 values.
        private static readonly Lazy<OfflinePoolManifest> ClassicTgtCache = new Lazy<OfflinePoolManifest>(() =>
            new OfflinePoolManifest(Cards.All.Where(c => Cards.IsFormatLegal(c, FormatType.FT_CLASSIC, ClassicEra.GrandTournament))
                    .Select(Loader.TgtEraCatalog.Variant).OrderBy(c => c.AssetId).ToArray(),
                Loader.TgtEraCatalog.Policy, Loader.TgtEraCatalog.ManifestSets.ToArray(), (int)CardSet.LOE,
                Cards.All.Where(c => Loader.ClassicMatchCatalog.Contains(c.Id) || Loader.TgtEraCatalog.IsExpansionCard(c))
                    .Select(Loader.TgtEraCatalog.Variant).OrderBy(c => c.AssetId)));
        internal static OfflinePoolManifest ClassicTgt => ClassicTgtCache.Value;

        // The Year of the Kraken: the Classic printings plus Blackrock Mountain through Mean Streets of Gadgetzan, each member
        // as the era plays it.
        private static readonly Lazy<OfflinePoolManifest> ClassicKrakenCache = new Lazy<OfflinePoolManifest>(() =>
            new OfflinePoolManifest(Cards.All.Where(c => Cards.IsFormatLegal(c, FormatType.FT_CLASSIC, ClassicEra.Kraken))
                    .Select(Loader.KrakenEraCatalog.Variant).OrderBy(c => c.AssetId).ToArray(),
                Loader.KrakenEraCatalog.Policy, Loader.KrakenEraCatalog.ManifestSets.ToArray(), (int)CardSet.GANGS,
                Cards.All.Where(c => Loader.ClassicMatchCatalog.Contains(c.Id) || Loader.KrakenEraCatalog.IsExpansionCard(c))
                    .Select(Loader.KrakenEraCatalog.Variant).OrderBy(c => c.AssetId)));
        internal static OfflinePoolManifest ClassicKraken => ClassicKrakenCache.Value;

        internal static OfflinePoolManifest ForClassic(ClassicEra era) =>
            era == ClassicEra.GrandTournament ? ClassicTgt : era == ClassicEra.Kraken ? ClassicKraken : Classic;

        private OfflinePoolManifest(Card[] cards, string policy, string[] sets, int newestSetId, IEnumerable<Card> catalog)
        {
            if (cards.Length == 0) throw new InvalidDataException("Classic match catalog is missing.");
            PolicyVersion = policy; SamplingVersion = CurrentSamplingVersion;
            NewestSetId = newestSetId; Sets = Array.AsReadOnly(sets);
            Standard = Array.AsReadOnly(cards.Select(c => new OfflinePoolPolicy.Member(c)).ToArray());
            Past = Array.Empty<OfflinePoolPolicy.Member>();
            var metadata = new StringBuilder();
            foreach (var card in catalog)
            {
                Record(metadata, "card", card.Id, Number(card.AssetId));
                foreach (var tag in card.Tags.OrderBy(t => t.Key))
                    Record(metadata, "tag", Number((int)tag.Key), Number(tag.Value));
            }
            CatalogDigest = Sha256(metadata.ToString());
            Hash = Sha256(CanonicalText());
        }

        internal OfflinePoolManifest(OfflinePoolPolicy policy, string policyVersion, string samplingVersion)
        {
            PolicyVersion = policyVersion; SamplingVersion = samplingVersion;
            Sets = Array.AsReadOnly(policy.Sets.ToArray());
            var selectedMeta = policy.Metas.SingleOrDefault(m => m.Id == policy.ActiveMetaId);
            // Frozen v1 catalogs predate meta metadata and always used Black Empire.
            NewestSetId = selectedMeta == null ? 1994 : selectedMeta.SetIds[policy.NewestSet];
            var members = policy.Members.OrderBy(m => m.DbfId).ToArray();
            if (members.Select(m => m.DbfId).Distinct().Count() != members.Length ||
                members.Select(m => m.CardId).Distinct(StringComparer.Ordinal).Count() != members.Length)
                throw new InvalidDataException("Duplicate/conflicting manifest identity");
            Standard = Array.AsReadOnly(members.Where(m => m.Scope == "Standard").ToArray());
            Past = Array.AsReadOnly(members.Where(m => m.Scope == "Past").ToArray());

            var metadata = new StringBuilder("offline-pool-metadata\n");
            Record(metadata, "client-build", policy.ClientBuild);
            if (policy.ActiveMetaId != null) Record(metadata, "active-meta", policy.ActiveMetaId);
            foreach (var meta in policy.Metas.OrderBy(m => m.Id, StringComparer.Ordinal))
            {
                Record(metadata, "meta", meta.Id);
                Record(metadata, "meta-newest-set", meta.NewestSet);
                foreach (var set in meta.Sets) Record(metadata, "meta-set", set, Number(meta.SetIds[set]));
                foreach (var id in meta.ExtraCards.OrderBy(id => id, StringComparer.Ordinal))
                    Record(metadata, "meta-extra-card", id, Number(meta.ExtraCardSetIds[id]));
            }
            foreach (var pair in policy.SourceHashes.OrderBy(p => p.Key, StringComparer.Ordinal))
                Record(metadata, "source", pair.Key, pair.Value);
            foreach (var m in members)
            {
                Record(metadata, "member", Number(m.DbfId), m.CardId, m.Scope, m.Set, m.Type, Number(m.Cost), m.Rarity, m.SpellSchool);
                Record(metadata, "classes", m.Classes.OrderBy(s => s, StringComparer.Ordinal).ToArray());
                Record(metadata, "races", m.Races.OrderBy(s => s, StringComparer.Ordinal).ToArray());
                foreach (var tag in m.Tags.OrderBy(p => p.Key)) Record(metadata, "tag", Number(tag.Key), Number(tag.Value));
            }
            CatalogDigest = Sha256(metadata.ToString());
            Hash = Sha256(CanonicalText());
        }

        // UTF-8 without BOM, LF records, explicit labels, invariant numbers. Each field is
        // byte-length-prefixed (length:value), so even embedded separators cannot alias.
        internal string CanonicalText()
        {
            var text = new StringBuilder("offline-pool-manifest\n");
            Record(text, "schema", Number(SchemaVersion));
            Record(text, "policy", PolicyVersion);
            Record(text, "sampling", SamplingVersion);
            Record(text, "sets", Sets.ToArray());
            Record(text, "catalog-sha256", CatalogDigest);
            Record(text, "standard", Number(Standard.Count));
            foreach (var m in Standard) Record(text, "member", Number(m.DbfId), m.CardId);
            Record(text, "past", Number(Past.Count));
            foreach (var m in Past) Record(text, "member", Number(m.DbfId), m.CardId);
            return text.ToString();
        }

        internal static OfflinePoolManifest ValidateInstalled(string policyVersion, string manifestHash)
        {
            try
            {
                var installed = policyVersion == "classic-v2" ? Classic : policyVersion == Loader.TgtEraCatalog.Policy ? ClassicTgt
                    : policyVersion == Loader.KrakenEraCatalog.Policy ? ClassicKraken : Installed;
                if (policyVersion != installed.PolicyVersion || manifestHash != installed.Hash)
                    throw new SerializationException("Snapshot offline pool policy/hash missing or mismatched.");
                return installed;
            }
            catch (InvalidDataException error)
            {
                throw new SerializationException("Invalid installed offline pool manifest.", error);
            }
        }

        private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
        private static void Record(StringBuilder text, string label, params string[] fields)
        {
            text.Append(label);
            foreach (var field in fields) text.Append(' ').Append(Number(Encoding.UTF8.GetByteCount(field))).Append(':').Append(field);
            text.Append('\n');
        }
        private static string Sha256(string text)
        {
            using (var sha = SHA256.Create())
                return string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(text)).Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));
        }
    }
}
