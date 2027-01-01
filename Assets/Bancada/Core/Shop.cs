using System;
using System.Collections.Generic;

namespace RaizEFrasco.Core
{
    public sealed class Potion
    {
        public readonly string EffectName;
        public readonly int Stars;

        public Potion(string effectName, int stars)
        {
            EffectName = effectName;
            Stars = stars;
        }
    }

    public sealed class Order
    {
        public readonly string Text, Best, Also;

        public Order(string text, string best, string also = null)
        {
            Text = text;
            Best = best;
            Also = also;
        }

        public static readonly Order[] All =
        {
            new Order("A lenha molhou na chuva e não acende de jeito nenhum.", "Fogo"),
            new Order("Meu forno apagou e a massa do pão já está crescendo.", "Fogo"),
            new Order("Faz um frio danado no meu sítio. Queria dormir quentinho.", "Fogo", "Sono"),
            new Order("Cortei a mão na enxada e não para de arder.", "Cura"),
            new Order("Estou com uma tosse que não passa há uma semana.", "Cura"),
            new Order("A gripe me derrubou. Preciso melhorar, ou pelo menos descansar.", "Cura", "Sono"),
            new Order("Faz três noites que não prego o olho.", "Sono"),
            new Order("O vizinho canta a noite inteira. Quero uma noite de paz.", "Sono"),
            new Order("A dor nas costas não me deixa dormir.", "Sono", "Cura"),
        };
    }

    public sealed class Haggle
    {
        public const int MaxHits = 3, MaxMisses = 2;
        const float HitBonus = 0.15f, MissPenalty = 0.2f, Floor = 0.6f; // frações do preço inicial
        static readonly float[] Speeds = { 0.95f, 1.25f, 1.5f };
        static readonly float[] Widths = { 0.17f, 0.12f, 0.085f };
        static readonly float[] Drifts = { 0f, 0.12f, 0.2f }; // frações da barra por segundo

        readonly Random random;
        float price, phase, drift; // drift: fase do vaivém da zona

        public readonly int StartPrice;
        public int Hits { get; private set; }
        public int Misses { get; private set; }
        public bool Over => Hits >= MaxHits || Misses >= MaxMisses;
        public int Price => (int)Math.Round(price, MidpointRounding.AwayFromZero);
        /// <summary>Marker position, 0..1.</summary>
        public float Cursor { get; private set; }
        public float ZoneCentre { get; private set; }
        public float ZoneWidth { get; private set; }

        public Haggle(int startPrice, Random random)
        {
            this.random = random;
            StartPrice = startPrice;
            price = startPrice;
            NewZone();
        }

        void NewZone()
        {
            ZoneWidth = Widths[Hits];
            float room = 1f - ZoneWidth, at = (float)random.NextDouble() * room;
            ZoneCentre = ZoneWidth / 2f + at;
            drift = random.Next(2) == 0 ? at : 2f * room - at; // a segunda metade da fase anda para a esquerda
        }

        public void Tick(float dt)
        {
            if (Over) return;
            phase = (phase + dt * Speeds[Hits]) % 2f;
            Cursor = phase <= 1f ? phase : 2f - phase;
            if (Drifts[Hits] <= 0f) return;
            float room = 1f - ZoneWidth;
            drift = (drift + dt * Drifts[Hits]) % (2f * room);
            ZoneCentre = ZoneWidth / 2f + (drift <= room ? drift : 2f * room - drift);
        }

        public bool Strike()
        {
            if (Over) return false;
            bool hit = Math.Abs(Cursor - ZoneCentre) <= ZoneWidth / 2f;
            if (hit) { Hits++; price += StartPrice * HitBonus; }
            else { Misses++; price = Math.Max(price - StartPrice * MissPenalty, StartPrice * Floor); }
            if (!Over) NewZone();
            return hit;
        }
    }

    public enum OfferResult { Refused, Left, Accepted }

    public sealed class Shop
    {
        public const int Capacity = 8;

        readonly Random random;
        readonly List<Potion> stock = new List<Potion>(Capacity);
        readonly List<string> asked = new List<string>(); // textos já pedidos hoje
        string lastText;
        bool sonoAsked;
        int refusals;

        public Shop(Random random) => this.random = random;

        public int Gold { get; private set; }
        public int Day { get; private set; } = 1;
        /// <summary>Clients still to be served today, counting the one at the counter.</summary>
        public int ClientsLeft { get; private set; } = 3;
        public Order Current { get; private set; }
        public Haggle Haggle { get; private set; }
        public Potion Offered { get; private set; }
        public bool SonoKnown;
        public IReadOnlyList<Potion> Stock => stock;
        public bool Full => stock.Count >= Capacity;

        /// <summary>Ervas trazidas da masmorra (ainda sem receita que as use).</summary>
        public int Embauba { get; private set; }
        public int Jatoba { get; private set; }

        /// <summary>Tira do estoque as melhores poções do efeito, para levar à masmorra.</summary>
        public List<Potion> Take(string effect, int max)
        {
            var taken = new List<Potion>();
            while (taken.Count < max)
            {
                Potion best = null;
                foreach (var p in stock)
                    if (p != Offered && p.EffectName == effect && (best == null || p.Stars > best.Stars)) best = p;
                if (best == null) break;
                stock.Remove(best);
                taken.Add(best);
            }
            return taken;
        }

        public void Bring(int gold, int embauba, int jatoba)
        {
            Gold += gold;
            Embauba += embauba;
            Jatoba += jatoba;
        }

        public bool Add(Potion potion)
        {
            if (Full) return false;
            stock.Add(potion);
            return true;
        }

        public static int Price(string effect, int stars, bool also)
        {
            double value = effect == "Fogo" ? 20 : effect == "Cura" ? 24 : 36;
            value *= stars == 1 ? 0.6 : stars == 2 ? 1.0 : 1.5;
            if (also) value *= 0.6;
            return Math.Max(1, (int)Math.Round(value, MidpointRounding.AwayFromZero));
        }

        public void NextClient()
        {
            if (Current != null || ClientsLeft <= 0) return;
            bool third = Day == 1 && ClientsLeft == 1;
            // no dia 1 o pedido de Sono fica para o terceiro, para o jogador descobrir o efeito
            bool sono = third || (Day > 1 && (SonoKnown || !sonoAsked));
            var choices = new List<Order>();
            foreach (var order in Order.All)
                if ((third ? order.Best == "Sono" : sono || order.Best != "Sono") && order.Text != lastText && !asked.Contains(order.Text))
                    choices.Add(order);
            Current = choices[random.Next(choices.Count)];
            lastText = Current.Text;
            asked.Add(lastText);
            sonoAsked |= Current.Best == "Sono";
            refusals = 0;
        }

        public OfferResult Offer(Potion potion)
        {
            if (Current == null || Haggle != null || !stock.Contains(potion)) return OfferResult.Refused;
            bool also = potion.EffectName == Current.Also;
            if (potion.EffectName != Current.Best && !also)
            {
                if (++refusals < 2) return OfferResult.Refused;
                Dismiss();
                return OfferResult.Left;
            }
            Offered = potion;
            Haggle = new Haggle(Price(potion.EffectName, potion.Stars, also), random);
            return OfferResult.Accepted;
        }

        public void Sell()
        {
            if (Haggle == null) return;
            Gold += Haggle.Price;
            stock.Remove(Offered);
            Dismiss();
        }

        // depois do primeiro lance não dá para desfazer, senão os erros sairiam de graça
        public bool CanCancel => Haggle != null && Haggle.Hits + Haggle.Misses == 0;

        public void Cancel()
        {
            if (CanCancel) Withdraw();
        }

        void Withdraw()
        {
            Haggle = null;
            Offered = null;
        }

        public void Dismiss()
        {
            if (Current == null) return;
            Withdraw();
            Current = null;
            ClientsLeft--;
        }

        public void Sleep()
        {
            if (ClientsLeft > 0) return;
            Day++;
            ClientsLeft = 4;
            asked.Clear();
            sonoAsked = false;
        }
    }
}
