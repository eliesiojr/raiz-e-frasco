using System;
using System.Collections.Generic;
using System.Numerics;

namespace RaizEFrasco.Core
{
    public enum FoeKind { Slime, Wolf }
    public enum WolfState { Chase, Crouch, Lunge, Rest }
    public enum RunState { Fighting, Cleared, Died, Home }

    public sealed class Foe
    {
        public const int MaxSlime = 6, MaxWolf = 10;
        public readonly FoeKind Kind;
        public Vector2 Position, Push, Aim;
        public int Health;
        public float Burn, Flash, Clock; // Burn: segundos em chamas; Flash: acabou de apanhar
        public WolfState State;
        internal bool Spread;

        public Foe(FoeKind kind, Vector2 at)
        {
            Kind = kind;
            Position = at;
            Health = kind == FoeKind.Slime ? MaxSlime : MaxWolf;
        }

        public float Radius => Kind == FoeKind.Slime ? 0.4f : 0.45f;
    }

    public sealed class Pickup
    {
        public readonly bool Jatoba;
        public readonly Vector2 Position;

        public Pickup(bool jatoba, Vector2 at)
        {
            Jatoba = jatoba;
            Position = at;
        }
    }

    /// <summary>Uma ida à Mata fechada: três salas de combate. Sem Unity, para dar para testar.</summary>
    public sealed class Dungeon
    {
        public const int Rooms = 3, MaxHealth = 10, MaxFire = 3, MaxCure = 1;
        public const float HalfWidth = 7.6f, HalfHeight = 3.7f, HeroRadius = 0.35f;
        public const float HeroSpeed = 5f, SwingCooldown = 0.4f, SwingReach = 1.5f, SafeTime = 0.8f;
        public const float ThrowRange = 5f, ThrowTime = 0.3f, BlastRadius = 1.3f, SpreadRadius = 1.8f;
        public const int SwordDamage = 2, FireBonus = 2;
        static readonly Vector2 Start = new Vector2(0f, -2.9f);
        /// <summary>Saídas, que só abrem com a sala limpa.</summary>
        public static readonly Vector2 Onward = new Vector2(0f, HalfHeight), Back = new Vector2(0f, -HalfHeight);

        readonly Random random;
        public readonly List<Foe> Foes = new List<Foe>();
        public readonly List<Pickup> Pickups = new List<Pickup>();
        public readonly List<Vector2> Bushes = new List<Vector2>();
        public const float BushRadius = 0.55f;
        readonly List<Potion> fire, cure;

        public Vector2 Hero { get; private set; } = Start;
        public Vector2 Facing { get; private set; } = new Vector2(0f, 1f);
        public int Health { get; private set; } = MaxHealth;
        public int Room { get; private set; } = 1;
        public RunState State { get; private set; }
        public int Gold { get; private set; }
        public int Embauba { get; private set; }
        public int Jatoba { get; private set; }
        public float Cooldown { get; private set; }
        public float Safe { get; private set; }
        public float Flying { get; private set; } // segundos até o frasco estourar
        public Vector2 ThrowFrom { get; private set; }
        public Vector2 ThrowTo { get; private set; }
        Potion thrown;
        public int FireLeft => fire.Count;
        public int CureLeft => cure.Count;
        /// <summary>O que não foi usado volta para o estoque, mesmo se o herói cair.</summary>
        public IEnumerable<Potion> Unused { get { foreach (var p in fire) yield return p; foreach (var p in cure) yield return p; } }

        public Dungeon(Random random, List<Potion> fire, List<Potion> cure)
        {
            this.random = random;
            this.fire = fire;
            this.cure = cure;
            Fill();
        }

        float Range(float a, float b) => a + (b - a) * (float)random.NextDouble();

        Vector2 Spot() // longe da entrada e das saídas
        {
            for (int tries = 0; ; tries++)
            {
                var p = new Vector2(Range(-6.4f, 6.4f), Range(-0.4f, 2.7f));
                bool free = tries > 50;
                if (!free)
                {
                    free = true;
                    foreach (var b in Bushes) free &= Vector2.Distance(p, b) > 1.5f;
                    foreach (var f in Foes) free &= Vector2.Distance(p, f.Position) > 1.2f;
                    foreach (var i in Pickups) free &= Vector2.Distance(p, i.Position) > 1f;
                }
                if (free) return p;
            }
        }

        void Fill()
        {
            Foes.Clear();
            Pickups.Clear();
            Bushes.Clear();
            int bushes = random.Next(2, 5), slimes = 3, wolves = Room == Rooms ? 2 : 1, herbs = random.Next(1, 4);
            for (int i = 0; i < bushes; i++) Bushes.Add(Spot());
            for (int i = 0; i < slimes; i++) Foes.Add(new Foe(FoeKind.Slime, Spot()));
            // lobo começa parado um instante, para não dar bote na entrada
            for (int i = 0; i < wolves; i++) Foes.Add(new Foe(FoeKind.Wolf, Spot()) { State = WolfState.Rest, Clock = 1f });
            for (int i = 0; i < herbs; i++) Pickups.Add(new Pickup(random.Next(2) == 0, Spot()));
        }

        /// <summary>move: direção das teclas; aim: ponto do mouse.</summary>
        public void Tick(float dt, Vector2 move, Vector2 aim)
        {
            if (State == RunState.Died || State == RunState.Home) return;
            Cooldown = Math.Max(0f, Cooldown - dt);
            Safe = Math.Max(0f, Safe - dt);
            var look = aim - Hero;
            if (look.LengthSquared() > 0.01f) Facing = Vector2.Normalize(look);
            if (move.LengthSquared() > 1f) move = Vector2.Normalize(move);
            Hero = Keep(Hero + move * HeroSpeed * dt, HeroRadius);

            if (Flying > 0f && (Flying -= dt) <= 0f) Burst();
            foreach (var foe in Foes) Step(foe, dt);
            if (State == RunState.Died) return;
            Spread();

            for (int i = Pickups.Count - 1; i >= 0; i--)
            {
                if (Vector2.Distance(Hero, Pickups[i].Position) > 0.6f) continue;
                if (Pickups[i].Jatoba) Jatoba++; else Embauba++;
                Pickups.RemoveAt(i);
            }

            if (State != RunState.Cleared) return;
            // só sai quem anda na direção da saída: limpar a sala perto dela não leva ninguém sem querer
            if (move.Y < 0f && Vector2.Distance(Hero, Back) < 0.5f) State = RunState.Home;
            else if (Room < Rooms && move.Y > 0f && Vector2.Distance(Hero, Onward) < 0.5f)
            {
                Room++;
                Hero = Start;
                Flying = 0f;
                Fill();
                State = RunState.Fighting;
            }
        }

        Vector2 Keep(Vector2 p, float radius)
        {
            foreach (var bush in Bushes)
            {
                var d = p - bush;
                float far = BushRadius + radius, length = d.Length();
                if (length < far) p = bush + (length > 1e-4f ? d / length : new Vector2(0f, -1f)) * far;
            }
            return Vector2.Clamp(p, new Vector2(-HalfWidth, -HalfHeight), new Vector2(HalfWidth, HalfHeight));
        }

        void Step(Foe foe, float dt)
        {
            foe.Burn = Math.Max(0f, foe.Burn - dt);
            foe.Flash = Math.Max(0f, foe.Flash - dt);
            var to = Hero - foe.Position;
            float far = to.Length();
            var toward = far > 1e-4f ? to / far : Vector2.Zero;
            var velocity = Vector2.Zero;

            if (foe.Kind == FoeKind.Slime)
            {
                foe.Clock = (foe.Clock + dt) % 0.9f;
                if (foe.Clock < 0.55f) velocity = toward * 2.6f; // pula e descansa
            }
            else
            {
                foe.Clock -= dt;
                if (foe.State == WolfState.Chase)
                {
                    velocity = toward * 2.8f;
                    if (far < 3.2f) { foe.State = WolfState.Crouch; foe.Clock = 0.5f; }
                }
                else if (foe.State == WolfState.Crouch)
                {
                    if (foe.Clock <= 0f) { foe.State = WolfState.Lunge; foe.Clock = 0.35f; foe.Aim = toward; }
                }
                else if (foe.State == WolfState.Lunge)
                {
                    velocity = foe.Aim * 10f;
                    if (foe.Clock <= 0f) { foe.State = WolfState.Rest; foe.Clock = 0.8f; }
                }
                else if (foe.Clock <= 0f) foe.State = WolfState.Chase;
            }

            foe.Position = Keep(foe.Position + (velocity + foe.Push) * dt, foe.Radius);
            foe.Push *= MathF.Exp(-10f * dt);

            if (Safe > 0f || Vector2.Distance(foe.Position, Hero) > foe.Radius + HeroRadius) return;
            Health = Math.Max(0, Health - (foe.Kind == FoeKind.Wolf && foe.State == WolfState.Lunge ? 2 : 1));
            Safe = SafeTime;
            if (Health == 0) State = RunState.Died;
        }

        /// <summary>Golpe de espada num leque de 140 graus. Falso se ainda não dá para bater.</summary>
        public bool Swing()
        {
            if (Cooldown > 0f || State == RunState.Died || State == RunState.Home) return false;
            Cooldown = SwingCooldown;
            for (int i = Foes.Count - 1; i >= 0; i--)
            {
                var foe = Foes[i];
                var to = foe.Position - Hero;
                float far = to.Length();
                if (far > SwingReach + foe.Radius) continue;
                var toward = far > 1e-4f ? to / far : Facing;
                if (far > 0.7f && Vector2.Dot(toward, Facing) < 0.34f) continue;
                foe.Health -= SwordDamage + (foe.Burn > 0f ? FireBonus : 0);
                foe.Flash = 0.15f;
                foe.Push = toward * 6f;
                if (foe.State == WolfState.Crouch) { foe.State = WolfState.Rest; foe.Clock = 0.3f; }
                if (foe.Health > 0) continue;
                Foes.RemoveAt(i);
                Gold += foe.Kind == FoeKind.Slime ? 2 : 4;
            }
            if (Foes.Count == 0) State = RunState.Cleared;
            return true;
        }

        public bool Throw(Vector2 aim)
        {
            if (fire.Count == 0 || Flying > 0f || State != RunState.Fighting) return false;
            thrown = fire[0];
            fire.RemoveAt(0);
            var to = aim - Hero;
            if (to.Length() > ThrowRange) to = Vector2.Normalize(to) * ThrowRange;
            ThrowFrom = Hero;
            ThrowTo = Hero + to;
            Flying = ThrowTime;
            return true;
        }

        void Burst()
        {
            Flying = 0f;
            foreach (var foe in Foes)
            {
                if (Vector2.Distance(foe.Position, ThrowTo) > BlastRadius + foe.Radius) continue;
                foe.Burn = 2f + 2f * thrown.Stars;
                foe.Spread = false;
            }
        }

        // cada monstro em chamas passa o fogo uma vez só (e quem recebe também), com o tempo que lhe resta
        void Spread()
        {
            foreach (var source in Foes)
            {
                if (source.Burn <= 0f || source.Spread) continue;
                foreach (var other in Foes)
                {
                    if (other == source || other.Burn > 0f || Vector2.Distance(source.Position, other.Position) > SpreadRadius) continue;
                    other.Burn = source.Burn;
                    source.Spread = true;
                }
            }
        }

        public bool Drink()
        {
            if (cure.Count == 0 || Health >= MaxHealth || State == RunState.Died || State == RunState.Home) return false;
            Health = Math.Min(MaxHealth, Health + 1 + 3 * cure[0].Stars);
            cure.RemoveAt(0);
            return true;
        }
    }
}
