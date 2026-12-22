using System;
using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// Card is spelled SabberStoneCore.Model.Card: the plugin build also references the client, which has its own Card.
// What the AI reads from a card's printed text, in one place: the deck-plan classifier (CardRoleClassifier) and the
// search's own checks share these rules, so a card's damage or buff reading cannot drift between them.
public static class CardText
{
    private static readonly Regex Markup = new Regex(@"<[^>]*>|\[x\]|[$#@]", RegexOptions.Compiled);
    private static readonly Regex Damage = new Regex(@"deal (\d+) damage", RegexOptions.Compiled);
    private static readonly Regex AllTargets = new Regex(@"(to|damage to) all (other |enemy |enemies|minions|characters)|to all enemies|all minions|all enemy minions|destroy all|each enemy|to all enemy", RegexOptions.Compiled);
    // The card text keeps a non-breaking space in "+2 Health"; it reads as "_" once lowered.
    private static readonly Regex GiveMinion = new Regex(@"^(give a minion (\+\d|divine shield|taunt)|double a minion's)", RegexOptions.Compiled);
    private static readonly Regex NotABuff = new Regex(@"damage|destroy|silence|enemy|-\d|transform|return|freeze", RegexOptions.Compiled);

    public static string PlainText(SabberStoneCore.Model.Card card) => Markup.Replace(card.Text ?? "", "").Replace('\n', ' ').ToLowerInvariant();

    public static int MaxDamage(string text)
    {
        int damage = 0;
        foreach (Match m in Damage.Matches(text)) damage = Math.Max(damage, int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture));
        return damage;
    }

    public static bool IsAoe(string text, int damage) => AllTargets.IsMatch(text) && (damage > 0 || text.Contains("destroy"));

    // Burn: spell (or battlecry) damage that can reach the enemy hero.
    public static bool IsBurn(SabberStoneCore.Model.Card card, string text, int damage) => damage >= 2 && (text.Contains("enemy hero")
        || text.Contains("your opponent") || text.Contains("to all enemies")
        || card.Type == CardType.SPELL && card.RequiresTarget && !text.Contains("minion"));

    private static readonly ConcurrentDictionary<string, int> burnDamage = new ConcurrentDictionary<string, int>(StringComparer.Ordinal);
    // A single-target burn spell's damage (its larger number, so a Combo's), else 0. AoE spells have their own hold.
    public static int BurnDamage(string cardId) => burnDamage.GetOrAdd(cardId, id =>
    {
        var card = Cards.FromId(id);
        if (card == null || card.Type != CardType.SPELL) return 0;
        string text = PlainText(card);
        int damage = MaxDamage(text);
        return IsBurn(card, text, damage) && !IsAoe(text, damage) ? damage : 0;
    });

    private static readonly ConcurrentDictionary<string, bool> buffOnly = new ConcurrentDictionary<string, bool>(StringComparer.Ordinal);
    // "Give a minion +2 Health. Draw a card." and the like: a spell whose whole effect on its target is a positive
    // grant, with no damage, destroy, silence or minus anywhere in its text.
    public static bool BuffOnly(string cardId) => buffOnly.GetOrAdd(cardId, id =>
    {
        var card = Cards.FromId(id);
        if (card == null || card.Type != CardType.SPELL) return false;
        string text = PlainText(card);
        return GiveMinion.IsMatch(text) && !NotABuff.IsMatch(text);
    });
}
