using System;
using System.Linq;
using NUnit.Framework;
using RaizEFrasco.Core;

namespace RaizEFrasco.Tests
{
    public class ShopTests
    {
        static Potion Right(Shop shop, int stars = 2) => new Potion(shop.Current.Best, stars);

        static Shop Open(int seed = 1, params Potion[] potions)
        {
            var shop = new Shop(new Random(seed));
            foreach (var potion in potions) shop.Add(potion);
            shop.NextClient();
            return shop;
        }

        static void Aim(Haggle haggle, bool hit)
        {
            // folga de 0.005 para dentro (acerto) ou para fora (erro), medida com a zona onde está agora
            float edge = hit ? -0.005f : 0.005f;
            for (int i = 0; i < 10000 && (Math.Abs(haggle.Cursor - haggle.ZoneCentre) < haggle.ZoneWidth / 2f + edge) != hit; i++)
                haggle.Tick(0.004f);
            Assert.That(haggle.Strike(), Is.EqualTo(hit));
        }

        [TestCase("Fogo", 1, false, 12)]
        [TestCase("Fogo", 2, false, 20)]
        [TestCase("Cura", 3, false, 36)]
        [TestCase("Sono", 3, false, 54)]
        [TestCase("Cura", 1, true, 9)]
        [TestCase("Sono", 2, true, 22)]
        public void Prices(string effect, int stars, bool also, int price) =>
            Assert.That(Shop.Price(effect, stars, also), Is.EqualTo(price));

        [Test]
        public void AlsoPotionIsAcceptedForLess()
        {
            for (int seed = 0; ; seed++)
            {
                var shop = Open(seed);
                if (shop.Current.Also == null) continue;
                var potion = new Potion(shop.Current.Also, 3);
                shop.Add(potion);
                Assert.That(shop.Offer(potion), Is.EqualTo(OfferResult.Accepted));
                Assert.That(shop.Haggle.Price, Is.EqualTo(Shop.Price(potion.EffectName, 3, true)));
                return;
            }
        }

        [Test]
        public void SecondRefusalSendsTheClientAway()
        {
            var wrong = new Potion("Nada", 3);
            var shop = Open(1, wrong);
            Assert.That(shop.Offer(wrong), Is.EqualTo(OfferResult.Refused));
            Assert.That(shop.Current, Is.Not.Null);
            Assert.That(shop.Offer(wrong), Is.EqualTo(OfferResult.Left));
            Assert.That((shop.Current, shop.ClientsLeft, shop.Stock.Count), Is.EqualTo(((Order)null, 2, 1)));
        }

        [Test]
        public void HaggleHitsRaiseAndEnd()
        {
            var haggle = new Haggle(100, new Random(3));
            foreach (int price in new[] { 115, 130, 145 })
            {
                Aim(haggle, true);
                Assert.That(haggle.Price, Is.EqualTo(price));
            }
            Assert.That(haggle.Over, Is.True);
            Assert.That(haggle.Strike(), Is.False);
            Assert.That(haggle.Price, Is.EqualTo(145));
        }

        [Test]
        public void HaggleMissesLowerEndAndStayAboveFloor()
        {
            var haggle = new Haggle(100, new Random(3));
            Aim(haggle, false);
            Aim(haggle, false);
            Assert.That((haggle.Price, haggle.Over), Is.EqualTo((60, true)));
        }

        [Test]
        public void HaggleHitsThenMiss()
        {
            var haggle = new Haggle(100, new Random(3));
            Aim(haggle, true);
            Aim(haggle, true);
            Aim(haggle, false);
            Assert.That((haggle.Price, haggle.Over), Is.EqualTo((110, false)));
        }

        [Test]
        public void ZoneDriftsOnlyAfterTheFirstHit()
        {
            var directions = new System.Collections.Generic.HashSet<int>();
            for (int seed = 0; seed < 20; seed++)
            {
                var haggle = new Haggle(100, new Random(seed));
                float centre = haggle.ZoneCentre;
                haggle.Tick(0.5f);
                Assert.That(haggle.ZoneCentre, Is.EqualTo(centre));
                Aim(haggle, true);
                centre = haggle.ZoneCentre;
                haggle.Tick(0.01f);
                Assert.That(haggle.ZoneCentre, Is.Not.EqualTo(centre));
                directions.Add(Math.Sign(haggle.ZoneCentre - centre));
                for (int i = 0; i < 2000; i++)
                {
                    haggle.Tick(i % 100 == 0 ? 1.7f : 0.016f);
                    Assert.That(haggle.ZoneCentre, Is.InRange(haggle.ZoneWidth / 2f - 1e-6f, 1f - haggle.ZoneWidth / 2f + 1e-6f));
                }
            }
            Assert.That(directions.Count, Is.EqualTo(2));
        }

        [Test]
        public void ZoneStaysInsideTheBar()
        {
            for (int seed = 0; seed < 300; seed++)
            {
                var haggle = new Haggle(20, new Random(seed));
                while (!haggle.Over)
                {
                    Assert.That(haggle.ZoneCentre - haggle.ZoneWidth / 2f, Is.GreaterThanOrEqualTo(-1e-6f));
                    Assert.That(haggle.ZoneCentre + haggle.ZoneWidth / 2f, Is.LessThanOrEqualTo(1f + 1e-6f));
                    haggle.Tick(1.7f);
                    Assert.That(haggle.Cursor, Is.InRange(0f, 1f));
                    haggle.Strike();
                }
            }
        }

        [Test]
        public void SellCancelDismiss()
        {
            var shop = Open();
            var potion = Right(shop);
            shop.Add(potion);
            var order = shop.Current;
            shop.Offer(potion);
            shop.Cancel();
            Assert.That((shop.Current, shop.Haggle, shop.Stock.Count, shop.Gold), Is.EqualTo((order, (Haggle)null, 1, 0)));
            shop.Offer(potion);
            int price = shop.Haggle.Price;
            shop.Sell();
            Assert.That((shop.Current, shop.Stock.Count, shop.Gold, shop.ClientsLeft), Is.EqualTo(((Order)null, 0, price, 2)));
            shop.NextClient();
            shop.Dismiss();
            Assert.That((shop.Gold, shop.ClientsLeft), Is.EqualTo((price, 1)));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void NoCancelAfterTheFirstStrike(bool hit)
        {
            var shop = Open();
            var potion = Right(shop);
            shop.Add(potion);
            shop.Offer(potion);
            Assert.That(shop.CanCancel, Is.True);
            Aim(shop.Haggle, hit);
            var haggle = shop.Haggle;
            shop.Cancel();
            Assert.That((shop.CanCancel, shop.Haggle, shop.Offered), Is.EqualTo((false, haggle, potion)));
            shop.Dismiss();
            Assert.That((shop.Current, shop.Haggle, shop.Stock.Count), Is.EqualTo(((Order)null, (Haggle)null, 1)));
        }

        [Test]
        public void FullStockTakesNoMore()
        {
            var shop = new Shop(new Random(1));
            for (int i = 0; i < 8; i++) Assert.That(shop.Add(new Potion("Fogo", 1)), Is.True);
            Assert.That(shop.Full, Is.True);
            Assert.That(shop.Add(new Potion("Cura", 1)), Is.False);
            Assert.That(shop.Stock.Count, Is.EqualTo(8));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DaysAndSonoRules(bool known)
        {
            int most = 0;
            for (int seed = 0; seed < 200; seed++)
            {
                var shop = new Shop(new Random(seed)) { SonoKnown = known };
                string last = null;
                for (int day = 1; day <= 4; day++)
                {
                    Assert.That((shop.Day, shop.ClientsLeft), Is.EqualTo((day, day == 1 ? 3 : 4)));
                    var orders = new Order[shop.ClientsLeft];
                    for (int i = 0; i < orders.Length; i++)
                    {
                        shop.Sleep(); // sem efeito com clientes na fila
                        shop.NextClient();
                        orders[i] = shop.Current;
                        Assert.That(orders[i].Text, Is.Not.EqualTo(last));
                        last = orders[i].Text;
                        shop.Dismiss();
                    }
                    Assert.That(orders.Select(o => o.Text).Distinct().Count(), Is.EqualTo(orders.Length));
                    int sono = orders.Count(o => o.Best == "Sono");
                    if (day == 1) Assert.That((sono, orders[2].Best), Is.EqualTo((1, "Sono")));
                    else if (!known) Assert.That(sono, Is.LessThanOrEqualTo(1));
                    else most = Math.Max(most, sono);
                    shop.Sleep();
                }
            }
            if (known) Assert.That(most, Is.GreaterThan(1));
        }
    }
}
