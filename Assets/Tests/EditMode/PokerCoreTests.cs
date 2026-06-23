using System.Collections.Generic;
using NCoinPoker.Core;
using NUnit.Framework;

public class PokerCoreTests
{
    [Test]
    public void HandEvaluatorRanksAllCategories()
    {
        AssertCategory(HandCategory.RoyalFlush, C(Suit.Hearts, Rank.Ten), C(Suit.Hearts, Rank.Jack), C(Suit.Hearts, Rank.Queen), C(Suit.Hearts, Rank.King), C(Suit.Hearts, Rank.Ace));
        AssertCategory(HandCategory.StraightFlush, C(Suit.Clubs, Rank.Seven), C(Suit.Clubs, Rank.Eight), C(Suit.Clubs, Rank.Nine), C(Suit.Clubs, Rank.Ten), C(Suit.Clubs, Rank.Jack));
        AssertCategory(HandCategory.FourOfAKind, C(Suit.Clubs, Rank.Four), C(Suit.Diamonds, Rank.Four), C(Suit.Hearts, Rank.Four), C(Suit.Spades, Rank.Four), C(Suit.Clubs, Rank.King));
        AssertCategory(HandCategory.FullHouse, C(Suit.Clubs, Rank.Ten), C(Suit.Diamonds, Rank.Ten), C(Suit.Hearts, Rank.Ten), C(Suit.Clubs, Rank.Two), C(Suit.Hearts, Rank.Two));
        AssertCategory(HandCategory.Flush, C(Suit.Spades, Rank.King), C(Suit.Spades, Rank.Nine), C(Suit.Spades, Rank.Jack), C(Suit.Spades, Rank.Five), C(Suit.Spades, Rank.Ace));
        AssertCategory(HandCategory.Straight, C(Suit.Clubs, Rank.Seven), C(Suit.Diamonds, Rank.Eight), C(Suit.Clubs, Rank.Nine), C(Suit.Hearts, Rank.Ten), C(Suit.Diamonds, Rank.Jack));
        AssertCategory(HandCategory.ThreeOfAKind, C(Suit.Hearts, Rank.Two), C(Suit.Clubs, Rank.Two), C(Suit.Diamonds, Rank.Two), C(Suit.Spades, Rank.Six), C(Suit.Hearts, Rank.Ace));
        AssertCategory(HandCategory.TwoPair, C(Suit.Clubs, Rank.Eight), C(Suit.Diamonds, Rank.Eight), C(Suit.Hearts, Rank.Seven), C(Suit.Spades, Rank.Seven), C(Suit.Clubs, Rank.Queen));
        AssertCategory(HandCategory.Pair, C(Suit.Clubs, Rank.Five), C(Suit.Diamonds, Rank.Five), C(Suit.Hearts, Rank.Jack), C(Suit.Spades, Rank.Ten), C(Suit.Clubs, Rank.Three));
        AssertCategory(HandCategory.HighCard, C(Suit.Clubs, Rank.King), C(Suit.Spades, Rank.Two), C(Suit.Clubs, Rank.Eight), C(Suit.Diamonds, Rank.Jack), C(Suit.Hearts, Rank.Six));
    }

    [Test]
    public void HandEvaluatorOrdersCategoriesByStrength()
    {
        var ordered = new[]
        {
            HandEvaluator.Evaluate(new[] { C(Suit.Clubs, Rank.King), C(Suit.Spades, Rank.Two), C(Suit.Clubs, Rank.Eight), C(Suit.Diamonds, Rank.Jack), C(Suit.Hearts, Rank.Six) }),
            HandEvaluator.Evaluate(new[] { C(Suit.Clubs, Rank.Five), C(Suit.Diamonds, Rank.Five), C(Suit.Hearts, Rank.Jack), C(Suit.Spades, Rank.Ten), C(Suit.Clubs, Rank.Three) }),
            HandEvaluator.Evaluate(new[] { C(Suit.Clubs, Rank.Eight), C(Suit.Diamonds, Rank.Eight), C(Suit.Hearts, Rank.Seven), C(Suit.Spades, Rank.Seven), C(Suit.Clubs, Rank.Queen) }),
            HandEvaluator.Evaluate(new[] { C(Suit.Hearts, Rank.Two), C(Suit.Clubs, Rank.Two), C(Suit.Diamonds, Rank.Two), C(Suit.Spades, Rank.Six), C(Suit.Hearts, Rank.Ace) }),
            HandEvaluator.Evaluate(new[] { C(Suit.Clubs, Rank.Seven), C(Suit.Diamonds, Rank.Eight), C(Suit.Clubs, Rank.Nine), C(Suit.Hearts, Rank.Ten), C(Suit.Diamonds, Rank.Jack) }),
            HandEvaluator.Evaluate(new[] { C(Suit.Spades, Rank.King), C(Suit.Spades, Rank.Nine), C(Suit.Spades, Rank.Jack), C(Suit.Spades, Rank.Five), C(Suit.Spades, Rank.Ace) }),
            HandEvaluator.Evaluate(new[] { C(Suit.Clubs, Rank.Ten), C(Suit.Diamonds, Rank.Ten), C(Suit.Hearts, Rank.Ten), C(Suit.Clubs, Rank.Two), C(Suit.Hearts, Rank.Two) }),
            HandEvaluator.Evaluate(new[] { C(Suit.Clubs, Rank.Four), C(Suit.Diamonds, Rank.Four), C(Suit.Hearts, Rank.Four), C(Suit.Spades, Rank.Four), C(Suit.Clubs, Rank.King) }),
            HandEvaluator.Evaluate(new[] { C(Suit.Clubs, Rank.Seven), C(Suit.Clubs, Rank.Eight), C(Suit.Clubs, Rank.Nine), C(Suit.Clubs, Rank.Ten), C(Suit.Clubs, Rank.Jack) }),
            HandEvaluator.Evaluate(new[] { C(Suit.Hearts, Rank.Ten), C(Suit.Hearts, Rank.Jack), C(Suit.Hearts, Rank.Queen), C(Suit.Hearts, Rank.King), C(Suit.Hearts, Rank.Ace) })
        };

        for (int i = 1; i < ordered.Length; i++)
        {
            Assert.Greater(ordered[i].CompareTo(ordered[i - 1]), 0);
        }
    }

    [Test]
    public void HandEvaluatorSupportsAceLowStraight()
    {
        HandResult result = HandEvaluator.Evaluate(new[]
        {
            C(Suit.Clubs, Rank.Ace),
            C(Suit.Diamonds, Rank.Two),
            C(Suit.Spades, Rank.Three),
            C(Suit.Hearts, Rank.Four),
            C(Suit.Clubs, Rank.Five),
            C(Suit.Diamonds, Rank.King),
            C(Suit.Spades, Rank.Nine)
        });

        Assert.AreEqual(HandCategory.Straight, result.Category);
        Assert.AreEqual(5, result.TieBreakers[0]);
    }

    [Test]
    public void HandEvaluatorComparesKickers()
    {
        HandResult aceKicker = HandEvaluator.Evaluate(new[]
        {
            C(Suit.Clubs, Rank.Five),
            C(Suit.Diamonds, Rank.Five),
            C(Suit.Spades, Rank.Ace),
            C(Suit.Hearts, Rank.Ten),
            C(Suit.Clubs, Rank.Three)
        });

        HandResult kingKicker = HandEvaluator.Evaluate(new[]
        {
            C(Suit.Clubs, Rank.Five),
            C(Suit.Diamonds, Rank.Five),
            C(Suit.Spades, Rank.King),
            C(Suit.Hearts, Rank.Ten),
            C(Suit.Clubs, Rank.Three)
        });

        Assert.Greater(aceKicker.CompareTo(kingKicker), 0);
    }

    [Test]
    public void PotManagerSplitsExactTie()
    {
        var contributions = new Dictionary<int, int>
        {
            [0] = 100,
            [1] = 100
        };
        var tiedHand = HandEvaluator.Evaluate(new[]
        {
            C(Suit.Clubs, Rank.Ace),
            C(Suit.Diamonds, Rank.Ace),
            C(Suit.Spades, Rank.King),
            C(Suit.Hearts, Rank.Queen),
            C(Suit.Clubs, Rank.Jack)
        });
        var hands = new Dictionary<int, HandResult>
        {
            [0] = tiedHand,
            [1] = tiedHand
        };

        Dictionary<int, int> payouts = PotManager.SplitShowdownPots(contributions, hands, new int[0]);

        Assert.AreEqual(100, payouts[0]);
        Assert.AreEqual(100, payouts[1]);
    }

    [Test]
    public void PotManagerHandlesSidePot()
    {
        var contributions = new Dictionary<int, int>
        {
            [0] = 50,
            [1] = 100,
            [2] = 100
        };
        var hands = new Dictionary<int, HandResult>
        {
            [0] = HandEvaluator.Evaluate(new[] { C(Suit.Clubs, Rank.Ace), C(Suit.Diamonds, Rank.Ace), C(Suit.Hearts, Rank.Two), C(Suit.Spades, Rank.Three), C(Suit.Clubs, Rank.Four) }),
            [1] = HandEvaluator.Evaluate(new[] { C(Suit.Clubs, Rank.King), C(Suit.Diamonds, Rank.King), C(Suit.Hearts, Rank.Two), C(Suit.Spades, Rank.Three), C(Suit.Clubs, Rank.Four) }),
            [2] = HandEvaluator.Evaluate(new[] { C(Suit.Clubs, Rank.Queen), C(Suit.Diamonds, Rank.Queen), C(Suit.Hearts, Rank.Two), C(Suit.Spades, Rank.Three), C(Suit.Clubs, Rank.Four) })
        };

        Dictionary<int, int> payouts = PotManager.SplitShowdownPots(contributions, hands, new int[0]);

        Assert.AreEqual(150, payouts[0]);
        Assert.AreEqual(100, payouts[1]);
        Assert.AreEqual(0, payouts[2]);
    }

    [Test]
    public void PotManagerExcludesFoldedPlayersFromPayout()
    {
        var contributions = new Dictionary<int, int>
        {
            [0] = 100,
            [1] = 100,
            [2] = 100
        };
        var hands = new Dictionary<int, HandResult>
        {
            [0] = HandEvaluator.Evaluate(new[] { C(Suit.Clubs, Rank.Ace), C(Suit.Diamonds, Rank.Ace), C(Suit.Hearts, Rank.Two), C(Suit.Spades, Rank.Three), C(Suit.Clubs, Rank.Four) }),
            [1] = HandEvaluator.Evaluate(new[] { C(Suit.Clubs, Rank.King), C(Suit.Diamonds, Rank.King), C(Suit.Hearts, Rank.Two), C(Suit.Spades, Rank.Three), C(Suit.Clubs, Rank.Four) })
        };

        Dictionary<int, int> payouts = PotManager.SplitShowdownPots(contributions, hands, new[] { 2 });

        Assert.AreEqual(300, payouts[0]);
        Assert.AreEqual(0, payouts[1]);
        Assert.AreEqual(0, payouts[2]);
    }

    [Test]
    public void PokerPlayerStateDoesNotAllowNegativeChips()
    {
        var player = new PokerPlayerState(0, "Player", 25, false);

        int paid = player.ContributeAdditional(100);

        Assert.AreEqual(25, paid);
        Assert.AreEqual(0, player.Chips);
        Assert.AreEqual(25, player.CurrentBet);
        Assert.AreEqual(25, player.TotalContribution);
    }

    private static void AssertCategory(HandCategory expected, params Card[] cards)
    {
        Assert.AreEqual(expected, HandEvaluator.Evaluate(cards).Category);
    }

    private static Card C(Suit suit, Rank rank)
    {
        return new Card(suit, rank);
    }
}
