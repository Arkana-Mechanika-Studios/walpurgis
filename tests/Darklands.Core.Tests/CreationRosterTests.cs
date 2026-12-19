using Darklands.Core.Characters;
using Darklands.Core.Characters.Creation;

namespace Darklands.Core.Tests;

/// <summary>The "Create a new party" menu's roster and party slots (R037 1462 0444).</summary>
public sealed class CreationRosterTests
{
    private static CreationRoster New() =>
        new(DefaultParty.Create(1, QuickstartTestNames.All).Slots, [.. Enumerable.Range(0, 5).Select(i => Enumerable.Repeat((byte)i, 24).ToArray())]);

    [Fact]
    public void OnlyFourSlotsAreFilledAndACharacterJoinsOnce()
    {
        var r = New();
        r.Add(new Character { Name = "Fifth" });
        Assert.Equal(0, r.AddToParty(2, "F01"));
        Assert.Equal(-1, r.AddToParty(2, "F01"));
        Assert.Equal(1, r.AddToParty(0, "F01"));
        Assert.Equal(2, r.AddToParty(1, "F01"));
        Assert.Equal(3, r.AddToParty(3, "F01"));
        Assert.Equal(-1, r.AddToParty(4, "F01"));
        Assert.Equal("Hans Muller", r.Member(0)!.Name);
        Assert.Same(r.SlotPalettes[0], r.Member(0)!.ImagePalette);
    }

    [Fact]
    public void TheSlotHoldsACopyAndHeraldryWrapsFromOToA()
    {
        var r = New();
        r.AddToParty(0, "F60");
        for (var k = 0; k < 14; k++)
        {
            r.NextShield(0);
        }
        Assert.Equal('O', r.Member(0)!.ShieldLetter);
        r.NextShield(0);
        Assert.Equal('A', r.Member(0)!.ShieldLetter);
        r.NextShield(0);
        Assert.Equal('A', r.Characters[0].ShieldLetter);
        r.DropFromParty(0);
        r.AddToParty(0, "F60");
        Assert.Equal('A', r.Member(0)!.ShieldLetter);
    }

    /// <summary>
    /// The creation menu's gear trick (reported on Discord, 2026-12-19): a made character joins the party, its starting kit is
    /// given to another member on the member sheet, it leaves (D) and joins again (A), and it has its kit again. Every round adds
    /// a full kit to the other member. The menu reads the slot's copy from charactr.tmp on each add (R037+0x0444 case A), and the
    /// sheet's gives change only the slots' copies, so the file's record keeps the kit. The roster and the gives stay so in every
    /// rule set (this is the Original rules' trick); the Fixed and Restored rules end it on the sheet, which gives nothing on the
    /// menu (OriginalBehaviour.FixNoGivesAtCreation, Darklands.Battles.Tests.CreationSheetGivesTests).
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AMadeCharacterGetsItsKitBackEachTimeItRejoins(bool dataSafe)
    {
        var r = New();
        var made = new Character { Name = "Made" };
        made.Pack.Add(new ItemStack(0x2C, 0, 10, 1, 1));
        made.Pack.Add(new ItemStack(0x30, 0, 10, 3, 1));
        r.Add(made);
        var giver = r.Characters.Count - 1;
        Assert.Equal(0, r.AddToParty(giver, "F01"));
        Assert.Equal(1, r.AddToParty(0, "F01"));
        var receiver = r.Member(1)!;
        // a give joins a stack of the same item, so the items are counted, not the stacks
        int Held(int code) => receiver.Pack.Where(i => i.Code == code).Sum(i => i.Count);
        var (firstKit, secondKit) = (Held(0x2C), Held(0x30));

        // the member sheet works on the menu's slots as the party (CharacterCreationScreen.MemberSheet)
        var s = TestGame.Create();
        s.Behaviour = dataSafe ? OriginalBehaviour.DataSafe : OriginalBehaviour.Faithful;
        for (var round = 1; round <= 3; round++)
        {
            s.Party = r.ToParty(1)!;
            while (s.Party.Slot(0).Pack.Stacks > 0)
            {
                Rules.PackRules.GiveStack(s, 0, 1, 0);           // Shift + give to member 2, as the sheet does
            }
            Assert.Equal(0, r.Member(0)!.Pack.Stacks);
            Assert.Equal(firstKit + round, Held(0x2C));
            Assert.Equal(secondKit + 3 * round, Held(0x30));

            Assert.True(r.DropFromParty(giver));
            Assert.Equal(0, r.AddToParty(giver, "F01"));
            Assert.Equal(2, r.Member(0)!.Pack.Stacks);          // the kit again, from the file's record
        }
    }

    [Fact]
    public void AddingToThePartyRecomputesTheEncumbrance()
    {
        // orig: R037+0x0D67 gear-weight for the slot; lockstep session chargen-created: a made character (nothing equipped, the
        // generator's 0x0A) is saved with +0x49 = 00
        var r = New();
        r.Add(new Character { Name = "Made", Encumbrance = 0x0A });
        Assert.Equal(0, r.AddToParty(4, "F01"));
        Assert.Equal(0, r.Member(0)!.Encumbrance);
        Assert.Equal(0x0A, r.Characters[4].Encumbrance);

        var weighed = new CreationRoster(DefaultParty.Create(1, QuickstartTestNames.All).Slots, [.. Enumerable.Range(0, 5).Select(i => new byte[24])],
            item: code => new Items.ItemDefinition(code, "", "", 0, 0, 7, 0, 0));
        weighed.Characters[0].Encumbrance = 0;
        weighed.AddToParty(0, "F01");
        var member = weighed.Member(0)!;
        var equipped = Enum.GetValues<Rules.EquipmentSlot>().Count(k => Rules.Inventory.Equipped(member, k, new PartyQueryResult()) != -1);
        Assert.True(equipped > 0);
        Assert.Equal(7 * equipped, member.Encumbrance);
    }

    [Fact]
    public void KillingMovesLaterCharactersDown()
    {
        var r = New();
        r.AddToParty(3, "F01");
        r.AddToParty(1, "F01");
        Assert.True(r.Kill(1));
        Assert.Equal(3, r.Characters.Count);
        Assert.Equal([2, -1, -1, -1, -1], r.Slots);
    }

    [Fact]
    public void ThePartyRunsToTheLastFilledSlotWithEmptyMembersBetween()
    {
        var r = New();
        Assert.Null(r.ToParty(5));
        r.AddToParty(0, "F01");
        r.AddToParty(1, "F01");
        r.DropFromParty(0);
        var party = r.ToParty(5)!;
        Assert.Equal(2, party.Slots.Count);
        Assert.False(party.Slots[0].OccupiesSlot);
        Assert.Equal(0, party.LeaderIndex);              // the leader variable stays 0, on the empty slot
        Assert.Equal(1, r.ToParty(5, leader: 1)!.LeaderIndex);
        Assert.Equal(5, party.Seed);
    }
}
