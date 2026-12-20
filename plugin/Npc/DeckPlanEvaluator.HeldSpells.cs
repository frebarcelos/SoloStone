using System;
using SabberStoneCore.Enums;

public sealed partial class DeckPlanEvaluator
{
    // held-spell-value (AiFixes): set from the profile by the searches that own this evaluator; default OFF = base.
    // A cheap spell was priced by its cost alone, below the 5.5 unknown card it can turn into and below the face damage
    // it can still deal. So era playtests (2026-12-19) showed a priest casting Power Word: Shield on the player's
    // Annoy-o-Tron only to draw, and a hunter firing Arcane Shot at an empty board's hero on turn 4.
    internal bool HeldSpellValue { get; set; }

    // A spell that draws already holds the card it draws: casting it for the card alone gains nothing.
    // A burn spell can still go face later: at the turn's normal face rate, low enemy life left out, so burning the
    // face pays only once the opponent's life makes each point worth more, and the +1 keeps the option to clear a minion.
    private double HeldSpellFloor(FairCard card, int turn)
    {
        if (card.Unknown || card.Type != CardType.SPELL) return 0;
        double floor = Roles(card.CardId, CardRole.Refill) ? 5.5 * k.UnknownCard : 0;
        int burn = CardText.BurnDamage(card.CardId);
        if (burn > 0 && turn >= 0)
            floor = Math.Max(floor, burn * W.EnemyLife * k.EnemyLife * Aggression(turn, int.MaxValue, int.MaxValue) + 1);
        return floor;
    }
}
