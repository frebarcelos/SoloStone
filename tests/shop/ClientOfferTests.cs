using System.Text.Json.Nodes;

// The complete shop (docs/SHOP.md): everything the player's client has is sold beside the curated items, in pages, and a
// save with such purchases opens before (or without) the client's list.
internal static class ClientOfferTests
{
    private static JsonNode Source()
    {
        using var stream = typeof(LocalShop).Assembly.GetManifestResourceStream("SoloStone.Shop.catalog-v1.json")!;
        return JsonNode.Parse(stream)!["CosmeticsSource"]!;
    }
    private static LocalShop Shipped()
    {
        var library = LocalShop.Default.Library;
        return LocalShop.Load(typeof(LocalShop).Assembly.GetManifestResourceStream("SoloStone.Shop.catalog-v1.json")!, () => library);
    }

    internal static void Run(string root, Action<bool, string> check, Action<Action, string> reject, Func<string, int, string> fresh)
    {
        var source = Source();
        var skins = source["ClientHeroSkins"]!.AsObject().Select(row => row.Key).ToArray();
        var backs = source["ClientCardBacks"]!.AsArray().Select(row => (int)row!).ToArray();
        var coins = source["ClientCoins"]!.AsArray().Select(row => (int)row!).ToArray();
        // A client that also lists what is never sold: the base heroes' look-alikes, ladder backs and ids newer than this version.
        var client = skins.Select((id, i) => new ClientCosmetic { Kind = "HeroSkin", HeroSkin = id, Name = i % 9 == 0 ? "Twin" : "Skin " + id, Tier = i % 3 })
            .Concat(new[] { "HERO_08", "HERO_08zz_future", null }.Select(id => new ClientCosmetic { Kind = "HeroSkin", HeroSkin = id, Name = "Not sold" }))
            .Concat(backs.Concat(LocalShop.LadderExclusiveCardBacks.Values).Concat(new[] { 0, 99999 })
                .Select(id => new ClientCosmetic { Kind = "CardBack", Id = id, Name = "Back " + id, Tier = id % 3, Season = id % 2 == 0 }))
            .Concat(coins.Concat(new[] { 1, 99999 }).Select(id => new ClientCosmetic { Kind = "Coin", Id = id, Name = "Coin " + id, Tier = 1 }))
            .Append(null).Append(new ClientCosmetic { Kind = "CardBack", Id = backs[0], Name = "Repeated" })
            .Append(new ClientCosmetic { Kind = "Board", Id = 3, Name = "Unknown kind" }).ToArray();

        var previous = LocalShop.TestOverride;
        try
        {
            var plain = Shipped(); var shop = Shipped();
            var curated = plain.Products.ToDictionary(p => p.Id);
            check(!plain.HasClientOffers && plain.ClientName("cardback-1") == null, "no client list: the curated shop alone");
            shop.OfferClientCosmetics(client);
            var all = shop.Products;
            var sold = all.Where(p => !p.verify).ToDictionary(p => p.Id);
            check(all.Select(p => p.Id).Distinct().Count() == all.Count, "every product id once");
            check(curated.Values.Where(p => !p.verify).All(p => sold[p.Id].Price == p.Price && !LocalShop.IsClientOffer(sold[p.Id])), "curated offers keep their price");
            check(curated.Values.Where(p => p.verify && p.Kind == "HeroSkin").All(p => sold[p.Id].Price == p.Price && LocalShop.IsClientOffer(sold[p.Id])),
                "a curated item still waiting for its check is sold at its curated price once the client has it");

            var earned = AchievementExclusiveCosmetics.All.Select(row => row.Id)
                .Concat(LocalClassRewards.Portraits.Select(row => "heroskin-" + row.Honored))
                .Concat(LocalShop.LadderExclusiveCardBacks.Values.Concat(LocalShop.ReservedCardBacks).Select(id => "cardback-" + id)).ToHashSet();
            check(!all.Any(p => earned.Contains(p.Id)), "nothing earned is ever sold");
            var expected = skins.Select(id => "heroskin-" + id).Concat(backs.Select(id => "cardback-" + id)).Concat(coins.Select(id => "coin-" + id))
                .Where(id => !earned.Contains(id)).ToHashSet();
            check(expected.SetEquals(sold.Values.Where(p => p.Kind is "HeroSkin" or "CardBack" or "Coin").Select(p => p.Id)),
                "every other hero skin, card back and coin of the client is sold, and no unknown id");
            Console.WriteLine("complete shop: " + expected.Count(id => id[0] == 'h') + " hero skins, " + expected.Count(id => id.StartsWith("cardback"))
                + " card backs, " + expected.Count(id => id.StartsWith("coin")) + " coins");
            foreach (string file in Directory.GetFiles(Path.Combine(RepoRoot.Find("data/runs")!, "data", "runs"), "*.json"))
                foreach (var reward in JsonNode.Parse(File.ReadAllText(file))!["cardBackRewards"]?.AsArray() ?? new JsonArray())
                    check(LocalShop.ReservedCardBacks.Contains((int)reward!["cardBack"]!), "run reward card back is reserved: " + Path.GetFileName(file));
            foreach (var (kind, prices) in new[] { ("HeroSkin", new[] { 1000, 1800, 2500 }), ("CardBack", new[] { 300, 500, 800 }), ("Coin", new[] { 250, 400, 600 }) })
                check(client.Where(row => row?.Kind == kind && !curated.ContainsKey(row.ProductId ?? "") && sold.ContainsKey(row.ProductId ?? ""))
                    .All(row => sold[row.ProductId].Price == prices[row.Tier]), kind + ": price by tier");
            var twins = sold.Values.Where(p => p.Kind == "HeroSkin").Select(p => p.Class + shop.ClientName(p.Id)).ToArray();
            check(twins.Distinct().Count() == twins.Length && twins.Any(name => name.EndsWith("Twin (2)")), "looks that share a name are numbered per class");

            // Bought with the client's list, opened again without it.
            LocalShop.TestOverride = shop;
            string path = fresh("client-offers", 50000);
            var picks = new[] { "HeroSkin", "CardBack", "Coin" }.SelectMany(kind => sold.Values.Where(p => p.Kind == kind && LocalShop.IsClientOffer(p))
                .GroupBy(p => p.Price).Select(group => group.First())).ToArray();
            using (var profile = new LocalProfile(path))
            {
                foreach (var pick in picks) check(profile.Purchase(pick.Id, 1, pick.Price, "offer-" + pick.Id).GoldPaid == pick.Price, "buys " + pick.Id);
                reject(() => profile.Purchase(picks[0].Id, 1, picks[0].Price, "again"), "one of each");
                reject(() => profile.Purchase("cardback-16", 1, 300, "reserved"), "a reserved card back cannot be bought");
            }
            foreach (var reopened in new[] { plain, shop })
            {
                LocalShop.TestOverride = reopened;
                using var profile = new LocalProfile(path);
                check(profile.Gold == 50000 - picks.Sum(p => p.Price) && picks.All(p => p.Kind == "HeroSkin" ? profile.OwnedHeroSkins.Contains(p.HeroSkin)
                    : p.Kind == "CardBack" ? profile.OwnedCardBacks.Contains(p.CardBack!.Value) : profile.OwnedCoins.Contains(p.Coin!.Value)),
                    "purchases stay owned with and without the client's list");
            }
            LocalShop.TestOverride = shop;
            Pages(check, reject, fresh);

            LocalShop.TestOverride = plain;
            NativeShopPurchase.Seed(null, null);
            check(!NativeShopPurchase.Products.Any(p => p.Kind == NativeShopPages.Kind)
                && NativeBundleHarness.BuildSections().Any(s => s.InternalName == "hero_skins")
                && !NativeBundleHarness.BuildSections().Any(s => s.InternalName == "heroes"), "without the client's list the curated layout stays");
        }
        finally { LocalShop.TestOverride = previous; NativeShopPages.Reset(); NativeShopPurchase.Seed(null, null); }
        Console.WriteLine("PASS complete shop: client offers, tier prices, earned items kept out, receipts without the client, pages");
    }

    private static void Pages(Action<bool, string> check, Action<Action, string> reject, Func<string, int, string> fresh)
    {
        var refused = new List<string>();
        NativeShopPages.Reset();
        NativeShopPurchase.Seed(null, refused.Add);
        check(refused.Count == 0, "every offer has a native id: " + refused.FirstOrDefault());
        var offered = NativeShopPurchase.Products;
        check(offered.Select(NativeShopPurchase.PmtId).Distinct().Count() == offered.Count
            && offered.All(p => NativeShopPurchase.IsLocalPmtId(NativeShopPurchase.PmtId(p))), "native ids are unique and in the local ranges");
        var tiles = offered.Where(p => p.Kind == NativeShopPages.Kind).ToArray();
        check(tiles.Length > 0 && tiles.All(NativeShopPurchase.IsSelectable), "page tiles exist and act on a click");
        var paged = offered.Where(p => p.Kind is "HeroSkin" or "CardBack" or "Coin").ToArray();
        var seen = new HashSet<string>();
        foreach (var step in new LocalShopProduct[] { null }.Concat(tiles))
        {
            if (step != null)
            {
                bool turned = NativeShopPages.Open(step);
                check(NativeShopPages.IsOpen(step) && (turned || step.NativeId % 100 == 1) && !NativeShopPages.Open(step), "opens " + step.Id + " once");
                check(NativeShopPurchase.TileName(step, false, true) == step.Description + "\nThis page", "the open page is named on its tile");
            }
            var sections = NativeBundleHarness.BuildSections();
            check(sections.Count(s => s.Attributes.ContainsKey("tab_id")) <= 5, "five native main tabs");
            check(sections.All(s => s.ProductOrder.Count <= NativeShopLayout.Capacity("standardsingle")), "native section capacity");
            int subTabs = 0, items = 0; string sub = null; var classes = new HashSet<string>();
            foreach (var section in sections)
            {
                if (section.Attributes.ContainsKey("tab_id")) { subTabs = 0; continue; }
                if (section.Attributes.ContainsKey("subtab_id")) { check(++subTabs <= 6, "six native sub-tabs"); sub = section.InternalName; items = 0; classes.Clear(); continue; }
                foreach (var product in section.ProductOrder.Select(row => NativeShopPurchase.Product(row.Item1)))
                {
                    if (product.Kind == NativeShopPages.Kind) { check(product.Class == sub, "page tiles stay in their sub-tab"); continue; }
                    if (product.Kind is not ("HeroSkin" or "CardBack" or "Coin")) continue;
                    seen.Add(product.Id); classes.Add(product.Class ?? "");
                    check(++items <= NativeShopPages.Size && classes.Count == 1, sub + ": at most one page of one class at a time");
                }
            }
        }
        check(seen.SetEquals(paged.Select(p => p.Id)), "every hero skin, card back and coin is on some page");
        foreach (var skins in paged.Where(p => p.Kind == "HeroSkin").GroupBy(p => p.Class))
        {
            var order = NativeShopTabs.HeroTabs.SelectMany(tab => NativeShopPages.Pages(tab.Id, offered)).SelectMany(page => page.Items).Where(p => p.Class == skins.Key).ToArray();
            var curated = order.TakeWhile(p => !LocalShop.IsClientOffer(p)).Count();
            check(order.Skip(curated).All(LocalShop.IsClientOffer) && order.Skip(curated).Zip(order.Skip(curated + 1)).All(pair => pair.First.Price >= pair.Second.Price),
                skins.Key + ": curated skins first, then the dearest tier");
        }
        var tile = tiles[0];
        var bundle = NativeBundleHarness.BuildBundle(tile, 0);
        check(bundle.GoldCost.Value.CurrentCost == 0 && !bundle.Attributes["tags"].Contains("show_price"), "a page tile shows no price");
        check(NativeShopTabs.OpenTab(paged) == NativeShopTabs.Heroes, "heroes open when no format has offers");
        using var profile = new LocalProfile(fresh("client-pages", 1000));
        reject(() => new NativeShopPurchase().Commit(profile, 1, NativeShopPurchase.PmtId(tile), "XSH", 1, 0), "a page tile can never be ordered");
        check(!NativeShopPurchase.Owned(profile, tile, 0) && profile.Gold == 1000, "a page tile is neither owned nor charged");
        NativeShopPages.Reset();
        NativeBundleHarness.RunPageClick(check, profile);
    }
}
