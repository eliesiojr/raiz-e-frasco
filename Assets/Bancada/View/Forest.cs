using System;
using System.Collections.Generic;
using RaizEFrasco.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using N = System.Numerics.Vector2;

namespace RaizEFrasco.View
{
    // a Mata fechada: desenha e comanda o que o Core.Dungeon calcula
    public sealed class Forest : MonoBehaviour
    {
        const int Ground = 0, Thing = 5, Body = 10, Hand = 14, Air = 20, Hud = 30, Veil = 60, Top = 62;
        const float RoomX = 60f;
        static readonly Vector2 LeftAt = new Vector2(-2f, -2.4f), RightAt = new Vector2(2f, -2.4f);

        Bench bench;
        Shop shop;
        Sounds sounds;
        Dungeon run;
        bool preparing, armed;
        float returnTo, swingTime = 1f, freeze, shake, swingWanted;
        bool throwWanted, drinkWanted;

        Transform panel, field;
        GameObject leftButton, rightButton;
        TextMesh title, body, leftText, rightText, roomText, fireText, cureText, lootText, hint, onwardText, backText;
        SpriteRenderer hero, sword, slash, flask, blast;
        Sprite slimeSprite, wolfSprite, jatobaSprite, embaubaSprite;
        readonly SpriteRenderer[] foes = new SpriteRenderer[6], flames = new SpriteRenderer[6], bars = new SpriteRenderer[6];
        readonly SpriteRenderer[] bushes = new SpriteRenderer[4], herbs = new SpriteRenderer[3], hearts = new SpriteRenderer[Dungeon.MaxHealth];
        float blastAge = 1f;

        internal bool Active => run != null;

        internal void Build(Bench owner)
        {
            bench = owner;
            shop = owner.shop;
            sounds = owner.sounds;
            transform.localPosition = new Vector2(RoomX, 0f);
            var cream = Art.Rgb(0xfff0d0);

            bench.Put(Art.Load("mata"), Vector2.zero, Ground, transform);
            slimeSprite = Art.Load("slime");
            wolfSprite = Art.Load("lobo");
            jatobaSprite = Art.Load("jatoba");
            embaubaSprite = Art.Load("embauba");
            var bush = Art.Load("moita");
            var glow = Art.Load("brilho");

            field = bench.Group("field", transform, Vector2.zero);
            for (int i = 0; i < bushes.Length; i++) bushes[i] = bench.Put(bush, Vector2.zero, Thing, field);
            for (int i = 0; i < herbs.Length; i++)
            {
                herbs[i] = bench.Put(jatobaSprite, Vector2.zero, Thing, field);
            }
            for (int i = 0; i < foes.Length; i++)
            {
                foes[i] = bench.Put(slimeSprite, Vector2.zero, Body, field);
                flames[i] = bench.Put(glow, Vector2.zero, Body - 1, field);
                flames[i].color = Art.Rgb(0xff6a10);
                flames[i].transform.localScale = new Vector3(1.6f * Art.ArtPpu / glow.texture.width, 1.6f * Art.ArtPpu / glow.texture.height, 1f);
                bars[i] = bench.Put(Art.Box(1f, 0.12f, Art.Rgb(0xd03a2a), 0), Vector2.zero, Air, field);
            }
            hero = bench.Put(Art.Load("heroi"), Vector2.zero, Body + 1, field);
            sword = bench.Put(Art.Load("espada", 0.1f, 0.5f), Vector2.zero, Hand, field);
            slash = bench.Put(Art.Load("golpe", 0f, 0.5f), Vector2.zero, Air, field);
            flask = bench.Put(Art.Load("frasco"), Vector2.zero, Air, field);
            flask.color = Bench.PotionColor("Fogo");
            flask.transform.localScale = Vector3.one * 0.6f;
            blast = bench.Put(Art.Ellipse(Dungeon.BlastRadius * 2f, Dungeon.BlastRadius * 2f, Color.white, Art.ArtPpu), Vector2.zero, Thing + 1, field);

            var heart = Art.Box(0.28f, 0.4f, Art.Rgb(0xe0483a), 1);
            for (int i = 0; i < hearts.Length; i++) hearts[i] = bench.Put(heart, new Vector2(-8.4f + i * 0.34f, 4.6f), Hud, transform);
            fireText = bench.Write("", new Vector2(-3.4f, 4.6f), 0.34f, Hud, cream, transform);
            cureText = bench.Write("", new Vector2(-0.4f, 4.6f), 0.34f, Hud, cream, transform);
            roomText = bench.Write("", new Vector2(2.6f, 4.6f), 0.34f, Hud, cream, transform);
            lootText = bench.Write("", new Vector2(6.2f, 4.6f), 0.34f, Hud, cream, transform);
            hint = bench.Write("", new Vector2(0f, -4.6f), 0.3f, Hud, cream, transform);
            onwardText = bench.Write("^ Seguir ^", new Vector2(0f, 3.6f), 0.4f, Hud, cream, transform);
            backText = bench.Write("v Voltar para a loja v", new Vector2(0f, -3.8f), 0.4f, Hud, cream, transform);

            panel = bench.Group("panel", transform, Vector2.zero);
            var veil = bench.Put(Art.Box(12f, 6f, Art.Rgb(0x1c100a)), Vector2.zero, Veil, panel);
            veil.color = new Color(1f, 1f, 1f, 0.94f);
            title = bench.Write("", new Vector2(0f, 2.5f), 0.6f, Top, cream, panel);
            body = bench.Write("", new Vector2(0f, 0f), 0.32f, Top, cream, panel);
            var sign = Art.Load("placa");
            leftText = Sign(sign, LeftAt, out leftButton);
            rightText = Sign(sign, RightAt, out rightButton);
        }

        TextMesh Sign(Sprite sign, Vector2 at, out GameObject button)
        {
            button = bench.Group("sign", panel, at).gameObject;
            bench.Put(sign, Vector2.zero, Top - 1, button.transform);
            return bench.Write("", Vector2.zero, 0.3f, Top, Art.Rgb(0xfff0d0), button.transform);
        }

        internal void Open()
        {
            returnTo = bench.cam.transform.position.x;
            bench.cam.transform.position = new Vector3(RoomX, 0f, -10f);
            // o estoque só sai quando o jogador clica em Entrar; até lá é uma sala de mentira, só para desenhar o fundo
            run = new Dungeon(new System.Random(), new List<Potion>(), new List<Potion>());
            preparing = true;
            armed = false;
            swingTime = blastAge = 1f;
            freeze = shake = swingWanted = 0f;
            throwWanted = drinkWanted = false;

            int fire = 0, cure = 0;
            foreach (var p in shop.Stock)
            {
                if (p == shop.Offered) continue;
                if (p.EffectName == "Fogo") fire++;
                else if (p.EffectName == "Cura") cure++;
            }
            Show("Mata fechada",
                "Você leva do estoque: " + Math.Min(fire, Dungeon.MaxFire) + " de Fogo e " + Math.Min(cure, Dungeon.MaxCure) + " de Cura\n" +
                "Ervas guardadas: " + shop.Embauba + " embaúba, " + shop.Jatoba + " jatobá\n\n" +
                "Andar: W A S D ou setas\nEspada: botão esquerdo (pode segurar)\n" +
                "Jogar Fogo: botão direito\nBeber Cura: tecla Q\n\n" +
                "Se desmaiar, perde o que pegou na mata.", "Voltar", "Entrar");
            Draw(0f);
        }

        void Show(string heading, string text, string left, string right)
        {
            title.text = heading;
            body.text = text;
            leftButton.SetActive(left != null);
            leftText.text = left ?? "";
            rightText.text = right;
            panel.gameObject.SetActive(true);
        }

        void Close()
        {
            run = null;
            bench.cam.transform.position = new Vector3(returnTo, 0f, -10f);
            bench.LeaveForest();
        }

        static Vector2 V(N p) => new Vector2(p.X, p.Y);

        internal void Tick(Vector2 mouse, float dt)
        {
            var pointer = Mouse.current;
            var keys = Keyboard.current;
            var at = mouse - new Vector2(RoomX, 0f);
            bool click = pointer != null && pointer.leftButton.wasPressedThisFrame;

            if (panel.gameObject.activeSelf)
            {
                if (!click) return;
                bool right = Bench.InBox(at, RightAt.x, RightAt.y, 0.85f, 0.32f);
                if (preparing && Bench.InBox(at, LeftAt.x, LeftAt.y, 0.85f, 0.32f)) Close();
                else if (preparing && right)
                {
                    preparing = false;
                    run = new Dungeon(new System.Random(), shop.Take("Fogo", Dungeon.MaxFire), shop.Take("Cura", Dungeon.MaxCure));
                    bench.StockChanged();
                    panel.gameObject.SetActive(false);
                    Draw(0f);
                }
                else if (right) Close();
                return;
            }

            // lidos antes da pausinha do impacto, para nenhum clique se perder
            if (click) { armed = true; swingWanted = 0.2f; }
            throwWanted |= pointer != null && pointer.rightButton.wasPressedThisFrame;
            drinkWanted |= keys != null && keys.qKey.wasPressedThisFrame;
            if (pointer == null || !pointer.leftButton.isPressed) armed = false;
            shake = Mathf.Max(0f, shake - dt * 3f);
            if (freeze > 0f) { freeze -= dt; return; } // pausinha no impacto

            var move = Vector2.zero;
            if (keys != null)
            {
                if (keys.aKey.isPressed || keys.leftArrowKey.isPressed) move.x -= 1f;
                if (keys.dKey.isPressed || keys.rightArrowKey.isPressed) move.x += 1f;
                if (keys.sKey.isPressed || keys.downArrowKey.isPressed) move.y -= 1f;
                if (keys.wKey.isPressed || keys.upArrowKey.isPressed) move.y += 1f;
            }

            int health = run.Health, room = run.Room, loot = run.Embauba + run.Jatoba;
            bool flying = run.Flying > 0f;
            var aim = new N(at.x, at.y);
            run.Tick(dt, new N(move.x, move.y), aim);

            swingWanted -= dt;
            if (armed || swingWanted > 0f)
            {
                int before = Total();
                if (run.Swing())
                {
                    swingTime = swingWanted = 0f;
                    sounds.Play(sounds.Puff, 0.15f);
                    if (Total() < before) { freeze = 0.05f; sounds.Play(sounds.Plop, 0.6f); }
                }
            }
            if (throwWanted && run.Throw(aim)) sounds.Play(sounds.Pop, 0.5f);
            if (drinkWanted && run.Drink()) sounds.Play(sounds.Discover, 0.5f);
            throwWanted = drinkWanted = false;

            if (flying && run.Flying <= 0f && run.Room == room) { blastAge = 0f; shake = 0.4f; sounds.Play(sounds.Puff, 0.8f); }
            if (run.Health < health) { shake = 1f; sounds.Play(sounds.Puff, 0.5f); }
            if (run.Embauba + run.Jatoba > loot) sounds.Play(sounds.Ting, 0.3f);
            if (run.Room != room) { blastAge = 1f; sounds.Play(sounds.Pop); }

            Draw(dt);
            if (run.State == RunState.Died || run.State == RunState.Home) Finish();
        }

        int Total() // vida somada dos monstros, para saber se o golpe pegou
        {
            int total = 0;
            foreach (var foe in run.Foes) total += foe.Health;
            return total;
        }

        void Finish()
        {
            foreach (var potion in run.Unused) shop.Add(potion);
            bool home = run.State == RunState.Home;
            string loot = run.Gold + " moedas, " + run.Embauba + " embaúba, " + run.Jatoba + " jatobá";
            if (home) shop.Bring(run.Gold, run.Embauba, run.Jatoba);
            sounds.Play(home ? sounds.Chime : sounds.Puff, 0.5f);
            Show(home ? "Você voltou!" : "Você desmaiou",
                (home ? "Trouxe: " : "Ficou na mata: ") + loot + "\nAs poções que não usou voltam para o estoque.", null, "Loja");
        }

        void Draw(float dt)
        {
            field.localPosition = new Vector2(Mathf.Sin(shake * 47f), Mathf.Cos(shake * 61f)) * (0.12f * shake);
            var at = V(run.Hero);
            var face = V(run.Facing);
            bool left = face.x < 0f;
            bool playing = !preparing;

            for (int i = 0; i < bushes.Length; i++)
            {
                bushes[i].enabled = playing && i < run.Bushes.Count;
                if (bushes[i].enabled) bushes[i].transform.localPosition = V(run.Bushes[i]);
            }
            for (int i = 0; i < herbs.Length; i++)
            {
                herbs[i].enabled = playing && i < run.Pickups.Count;
                if (!herbs[i].enabled) continue;
                var pickup = run.Pickups[i];
                herbs[i].sprite = pickup.Jatoba ? jatobaSprite : embaubaSprite;
                herbs[i].transform.localScale = Vector3.one * (pickup.Jatoba ? 1f : 0.5f);
                herbs[i].transform.localPosition = V(pickup.Position);
            }
            for (int i = 0; i < foes.Length; i++)
            {
                bool there = playing && i < run.Foes.Count;
                foes[i].enabled = there;
                flames[i].enabled = there && run.Foes[i].Burn > 0f;
                bars[i].enabled = there;
                if (!there) continue;
                var foe = run.Foes[i];
                var p = V(foe.Position);
                bool wolf = foe.Kind == FoeKind.Wolf;
                foes[i].sprite = wolf ? wolfSprite : slimeSprite;
                foes[i].flipX = wolf && foe.Position.X > run.Hero.X;
                float squash = wolf ? (foe.State == WolfState.Crouch ? 0.75f : 1f) : foe.Clock < 0.55f ? 1.1f : 0.85f;
                foes[i].transform.localScale = new Vector3(2f - squash, squash, 1f);
                foes[i].transform.localPosition = p;
                // branco não dá para clarear um sprite: apanhou fica vermelho, preparando o bote fica amarelo
                foes[i].color = foe.Flash > 0f ? Art.Rgb(0xff5050)
                    : foe.State == WolfState.Crouch ? Art.Rgb(0xffe060)
                    : foe.Burn > 0f ? Art.Rgb(0xffb070) : Color.white;
                flames[i].transform.localPosition = p;
                float full = wolf ? Foe.MaxWolf : Foe.MaxSlime;
                bars[i].transform.localScale = new Vector3(0.7f * foe.Health / full, 1f, 1f);
                bars[i].transform.localPosition = p + new Vector2(0f, 0.65f);
            }

            hero.enabled = sword.enabled = playing;
            hero.flipX = left;
            hero.transform.localPosition = at;
            hero.color = run.Safe > 0f && Mathf.Sin(run.Safe * 40f) > 0f ? new Color(1f, 1f, 1f, 0.35f) : Color.white;

            swingTime += dt;
            float angle = Vector2.SignedAngle(new Vector2(1f, 0f), face);
            float sweep = swingTime < 0.14f ? Mathf.Lerp(70f, -70f, swingTime / 0.14f) : 55f;
            sword.transform.localRotation = Quaternion.Euler(0f, 0f, angle + sweep);
            sword.transform.localPosition = at + new Vector2(left ? -0.2f : 0.2f, -0.15f);
            slash.enabled = playing && swingTime < 0.12f;
            slash.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
            slash.transform.localPosition = at + face * 0.4f;
            slash.color = new Color(1f, 1f, 1f, 1f - swingTime / 0.14f);

            flask.enabled = playing && run.Flying > 0f;
            if (flask.enabled)
            {
                float t = 1f - run.Flying / Dungeon.ThrowTime;
                flask.transform.localPosition = Vector2.Lerp(V(run.ThrowFrom), V(run.ThrowTo), t) + new Vector2(0f, Mathf.Sin(t * Mathf.PI));
                flask.transform.localRotation = Quaternion.Euler(0f, 0f, t * 540f);
            }
            blastAge += dt;
            blast.enabled = playing && blastAge < 0.35f;
            if (blast.enabled)
            {
                blast.transform.localPosition = V(run.ThrowTo);
                blast.color = new Color(1f, 0.5f, 0.1f, 0.75f * (1f - blastAge / 0.35f));
            }

            for (int i = 0; i < hearts.Length; i++)
                hearts[i].color = i < run.Health ? Color.white : new Color(0.2f, 0.2f, 0.2f, 0.8f);
            fireText.text = playing ? "Fogo x" + run.FireLeft : "";
            cureText.text = playing ? "Cura x" + run.CureLeft + " (Q)" : "";
            roomText.text = playing ? "Sala " + run.Room + " de " + Dungeon.Rooms : "";
            lootText.text = playing ? "Moedas " + run.Gold + "  Ervas " + (run.Embauba + run.Jatoba) : "";

            bool clear = playing && run.State == RunState.Cleared;
            onwardText.gameObject.SetActive(clear && run.Room < Dungeon.Rooms);
            backText.gameObject.SetActive(clear);
            hint.text = !playing ? "" : !clear ? "Derrote os monstros para abrir o caminho"
                : run.Room < Dungeon.Rooms ? "Suba para seguir, ou desça para voltar com o que pegou" : "Fim da mata: desça para voltar";
        }
    }
}
