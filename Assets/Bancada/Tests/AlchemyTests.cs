using System.Numerics;
using NUnit.Framework;
using RaizEFrasco.Core;

namespace RaizEFrasco.Tests
{
    public class AlchemyTests
    {
        static void Same(Vector2 expected, Vector2 actual) =>
            Assert.That(Vector2.Distance(expected, actual), Is.LessThan(1e-3f), $"{expected} != {actual}");

        static void Finish(Brew brew, string effect, int stars)
        {
            var result = brew.Pump(1f);
            Assert.That(result.Effect?.Name, Is.EqualTo(effect));
            Assert.That(result.Stars, Is.EqualTo(stars));
            Assert.That(brew.Position, Is.EqualTo(Vector2.Zero));
            Assert.That(brew.Pending, Is.Empty);
            Assert.That(brew.Heat, Is.Zero);
        }

        [Test]
        public void IngredientsStartAtZeroAndEndExactly()
        {
            var ends = new[]
            {
                (Ingredient.Pimenta, new Vector2(2.0f, 0.5f)), (Ingredient.Barbatimao, new Vector2(-1.6f, 1.4f)),
                (Ingredient.Maracuja, new Vector2(0.6f, -1.8f)), (Ingredient.Embauba, new Vector2(-2.2f, 0.2f)),
            };
            foreach (var (ingredient, end) in ends)
            {
                Assert.That(ingredient.Path.Length, Is.InRange(8, 20));
                Assert.That(ingredient.Path[0], Is.EqualTo(Vector2.Zero));
                Assert.That(ingredient.Path[ingredient.Path.Length - 1], Is.EqualTo(end));
            }
        }

        [Test]
        public void FogoThreeStars()
        {
            var brew = new Brew();
            brew.Add(Ingredient.Pimenta, 1f);
            brew.Add(Ingredient.Pimenta, 1f);
            brew.Stir(100f);
            Finish(brew, "Fogo", 3);
        }

        [Test]
        public void CuraThreeStarsStoppingPartWay()
        {
            var brew = new Brew();
            brew.Add(Ingredient.Barbatimao, 1f);
            brew.Add(Ingredient.Barbatimao, 1f);
            while (brew.Pending.Count > 0 && Vector2.Distance(brew.Position, brew.Effects[1].Position) > 0.12f) brew.Stir(0.05f);
            Assert.That(brew.Pending, Is.Not.Empty);
            Finish(brew, "Cura", 3);
        }

        [Test]
        public void SonoThreeStars()
        {
            var brew = new Brew();
            brew.Add(Ingredient.Maracuja, 1f);
            brew.Add(Ingredient.Maracuja, 1f);
            brew.Add(Ingredient.Embauba, 1f);
            brew.Stir(100f);
            Finish(brew, "Sono", 3);
        }

        [Test]
        public void GrindSetsHowFarTheIngredientGoes()
        {
            float Length(float grind)
            {
                var brew = new Brew();
                brew.Add(Ingredient.Maracuja, grind);
                float sum = 0f;
                foreach (var step in brew.Pending) sum += step.Length();
                return sum;
            }
            Assert.That(Length(0f) / Length(1f), Is.EqualTo(0.45f).Within(1e-4f));
            Assert.That(Length(0.5f) / Length(1f), Is.EqualTo(0.725f).Within(1e-4f));
        }

        [Test]
        public void StirNeverPassesTheEnd()
        {
            var brew = new Brew();
            brew.Add(Ingredient.Embauba, 1f);
            brew.Stir(100f);
            brew.Stir(100f);
            Same(new Vector2(-2.2f, 0.2f), brew.Position);
            Assert.That(brew.Pending, Is.Empty);
        }

        [Test]
        public void ManySmallStirsEqualOneBig()
        {
            var big = new Brew();
            var small = new Brew();
            foreach (var brew in new[] { big, small })
            {
                brew.Add(Ingredient.Maracuja, 1f);
                brew.Add(Ingredient.Pimenta, 0.3f);
            }
            big.Stir(2.5f);
            for (int i = 0; i < 250; i++) small.Stir(0.01f);
            Same(big.Position, small.Position);
        }

        [Test]
        public void PositionStaysInsideTheMap()
        {
            var brew = new Brew();
            for (int i = 0; i < 8; i++) brew.Add(Ingredient.Embauba, 1f);
            brew.Stir(100f);
            Assert.That(brew.Position.X, Is.EqualTo(-Brew.Bounds));
        }

        [Test]
        public void SonoIsDiscoveredOnApproachAndStaysSo()
        {
            var brew = new Brew();
            Assert.That(brew.Effects[2].Discovered, Is.False);
            brew.Add(Ingredient.Maracuja, 1f);
            brew.Add(Ingredient.Maracuja, 1f);
            brew.Stir(100f);
            Assert.That(brew.Effects[2].Discovered, Is.False, "two maracujás end 2.2 away");
            brew.Add(Ingredient.Embauba, 1f);
            brew.Stir(100f);
            Assert.That(brew.Effects[2].Discovered, Is.True);
            brew.Empty();
            Assert.That(brew.Effects[2].Discovered, Is.True);
        }

        [Test]
        public void PumpingFarFromEverythingGivesNoPotion()
        {
            var brew = new Brew();
            Assert.That(brew.Pump(0.5f), Is.Null);
            Assert.That(brew.Pump(0.5f).Effect, Is.Null);
            Assert.That(brew.Heat, Is.EqualTo(0.5f));
        }

        [TestCase(0f, 3)]
        [TestCase(0.15f, 3)]
        [TestCase(0.151f, 2)]
        [TestCase(0.35f, 2)]
        [TestCase(0.351f, 1)]
        [TestCase(0.6f, 1)]
        [TestCase(0.601f, 0)]
        public void StarBoundaries(float distance, int stars) => Assert.That(Effect.Stars(distance), Is.EqualTo(stars));

        [Test]
        public void CoolNeverGoesBelowZero()
        {
            var brew = new Brew();
            brew.Pump(0.3f);
            brew.Cool(1f);
            Assert.That(brew.Heat, Is.EqualTo(0.18f).Within(1e-5f));
            brew.Cool(100f);
            Assert.That(brew.Heat, Is.Zero);
        }

        [Test]
        public void GrinderFillsAfterFourteenUnits()
        {
            var grinder = new Grinder();
            for (int i = 0; i < 13; i++) grinder.AddWork(1f);
            Assert.That(grinder.Grind, Is.LessThan(1f));
            grinder.AddWork(1f);
            grinder.AddWork(5f);
            Assert.That(grinder.Grind, Is.EqualTo(1f));
        }
    }
}
