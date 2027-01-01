using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using RaizEFrasco.Core;

namespace RaizEFrasco.Tests
{
    public class DungeonTests
    {
        const float Dt = 1f / 60f;

        static List<Potion> Potions(string effect, int count, int stars = 3)
        {
            var list = new List<Potion>();
            for (int i = 0; i < count; i++) list.Add(new Potion(effect, stars));
            return list;
        }

        static Dungeon Open(int fire = 3, int cure = 1, int seed = 1) =>
            new Dungeon(new Random(seed), Potions("Fogo", fire), Potions("Cura", cure));

        // um slime parado logo acima do herói, sem mais nada na sala
        static Foe Alone(Dungeon d, FoeKind kind = FoeKind.Slime)
        {
            d.Foes.Clear();
            d.Bushes.Clear();
            d.Pickups.Clear();
            var foe = new Foe(kind, d.Hero + new Vector2(0f, 1.2f));
            d.Foes.Add(foe);
            return foe;
        }

        static Vector2 Up(Dungeon d) => d.Hero + new Vector2(0f, 2f);

        static void Wait(Dungeon d, float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt) d.Tick(Dt, Vector2.Zero, Up(d));
        }

        static void Clear(Dungeon d)
        {
            var foe = Alone(d);
            foe.Health = 1;
            Wait(d, 0.4f);
            d.Tick(Dt, Vector2.Zero, foe.Position);
            Assert.That(d.Swing(), Is.True);
            Assert.That(d.State, Is.EqualTo(RunState.Cleared));
        }

        static void Walk(Dungeon d, Vector2 to)
        {
            int room = d.Room;
            for (int i = 0; i < 600 && d.State != RunState.Home && d.Room == room; i++)
                d.Tick(Dt, Vector2.Normalize(to - d.Hero), to);
        }

        [Test]
        public void SwordHitsInFrontOnlyAndHasCooldown()
        {
            var d = Open();
            var foe = Alone(d);
            d.Tick(Dt, Vector2.Zero, d.Hero - new Vector2(0f, 2f));
            d.Swing();
            Assert.That(foe.Health, Is.EqualTo(6));
            Assert.That(d.Swing(), Is.False);
            Wait(d, 0.4f);
            foe.Position = d.Hero + new Vector2(0f, 1.2f);
            d.Tick(Dt, Vector2.Zero, foe.Position);
            d.Swing();
            Assert.That(foe.Health, Is.EqualTo(4));
        }

        [Test]
        public void FireFlaskMakesSwordHitTwiceAsHardAndFireSpreads()
        {
            var d = Open();
            var foe = Alone(d);
            var near = new Foe(FoeKind.Slime, foe.Position + new Vector2(1f, 0f));
            Assert.That(d.Throw(foe.Position + new Vector2(-1.2f, 0f)), Is.True);
            Assert.That(d.Throw(foe.Position), Is.False, "um frasco no ar de cada vez");
            Wait(d, 0.4f);
            d.Foes.Add(near);
            near.Position = foe.Position + new Vector2(1f, 0f);
            d.Tick(Dt, Vector2.Zero, foe.Position);
            Assert.That(foe.Burn, Is.GreaterThan(0f));
            Assert.That(near.Burn, Is.GreaterThan(0f));
            Assert.That(d.FireLeft, Is.EqualTo(2));
            d.Swing();
            Assert.That(foe.Health, Is.EqualTo(2));
        }

        [Test]
        public void CureHealsAndDeathLosesNothingBrought()
        {
            var d = Open();
            Assert.That(d.Drink(), Is.False, "vida cheia não gasta poção");
            var foe = Alone(d);
            foe.Position = d.Hero;
            d.Tick(Dt, Vector2.Zero, Up(d));
            Assert.That(d.Health, Is.EqualTo(9));
            Assert.That(d.Drink(), Is.True);
            Assert.That(d.Health, Is.EqualTo(10));
            for (int i = 0; i < 20 * 60; i++)
            {
                foe.Position = d.Hero;
                d.Tick(Dt, Vector2.Zero, Up(d));
            }
            Assert.That(d.State, Is.EqualTo(RunState.Died));
            Assert.That(new List<Potion>(d.Unused).Count, Is.EqualTo(3));
        }

        [Test]
        public void WolfWarnsThenLunges()
        {
            var d = Open();
            var wolf = Alone(d, FoeKind.Wolf);
            wolf.Position = d.Hero + new Vector2(0f, 3f);
            d.Tick(Dt, Vector2.Zero, Up(d));
            Assert.That(wolf.State, Is.EqualTo(WolfState.Crouch));
            Wait(d, 1f);
            Assert.That(d.Health, Is.EqualTo(8));
        }

        [Test]
        public void ThreeRoomsThenOnlyHome()
        {
            var d = Open();
            for (int room = 1; room <= Dungeon.Rooms; room++)
            {
                Assert.That(d.Room, Is.EqualTo(room));
                Clear(d);
                Walk(d, room < Dungeon.Rooms ? Dungeon.Onward : Dungeon.Back);
            }
            Assert.That(d.State, Is.EqualTo(RunState.Home));
            Assert.That(d.Gold, Is.EqualTo(6));
        }

        [Test]
        public void ClearingNextToAnExitDoesNotLeaveByItself()
        {
            var d = Open();
            Clear(d);
            for (int i = 0; i < 60; i++) d.Tick(Dt, Vector2.Zero, Up(d));
            Assert.That(d.State, Is.EqualTo(RunState.Cleared));
        }

        [Test]
        public void FireJumpsFromOneFoeToTheNext()
        {
            var d = Open();
            var a = Alone(d);
            a.Position = new Vector2(-3f, 2f);
            var b = new Foe(FoeKind.Slime, new Vector2(-1.5f, 2f));
            var c = new Foe(FoeKind.Slime, new Vector2(0f, 2f));
            d.Foes.Add(b);
            d.Foes.Add(c);
            a.Burn = 5f;
            d.Tick(Dt, Vector2.Zero, Up(d));
            Assert.That(c.Burn, Is.GreaterThan(0f));
        }

        [Test]
        public void ExitsAreShutWhileFighting()
        {
            var d = Open();
            Alone(d).Position = new Vector2(7f, 3f);
            for (int i = 0; i < 40; i++) d.Tick(Dt, new Vector2(0f, -1f), Up(d));
            Assert.That(d.State, Is.EqualTo(RunState.Fighting));
        }

        [Test]
        public void HerbsAreCollectedByWalkingOver()
        {
            var d = Open();
            Alone(d).Position = new Vector2(7f, 3f);
            d.Pickups.Add(new Pickup(true, d.Hero));
            d.Tick(Dt, Vector2.Zero, Up(d));
            Assert.That(d.Jatoba, Is.EqualTo(1));
        }

        [Test]
        public void ShopGivesTheBestPotionsAndKeepsWhatComesBack()
        {
            var shop = new Shop(new Random(1));
            shop.Add(new Potion("Fogo", 1));
            shop.Add(new Potion("Cura", 2));
            for (int i = 0; i < 3; i++) shop.Add(new Potion("Fogo", 3));
            var taken = shop.Take("Fogo", Dungeon.MaxFire);
            Assert.That(taken.ConvertAll(p => p.Stars), Is.EqualTo(new[] { 3, 3, 3 }));
            Assert.That(shop.Stock.Count, Is.EqualTo(2));
            shop.Bring(10, 2, 1);
            Assert.That((shop.Gold, shop.Embauba, shop.Jatoba), Is.EqualTo((10, 2, 1)));
        }
    }
}
