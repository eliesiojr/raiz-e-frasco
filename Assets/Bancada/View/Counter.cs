using System.Text;
using RaizEFrasco.Core;
using UnityEngine;

namespace RaizEFrasco.View
{
    // a sala da loja, e o que é comum às duas salas (placa de troca, dia e moedas)
    public sealed class Counter : MonoBehaviour
    {
        enum Client { Away, Arriving, Waiting, Leaving }

        // sorting orders
        const int Room = 0, Person = 3, Front = 5, Panel = 10, Item = 12, Label = 16, Effects = 30, Held = 40, Dark = 60;

        const float RoomX = 30f, SlideTime = 0.35f, WalkTime = 1.1f, TextHeight = 0.38f, Flask = 0.66f;
        const float PaperLeft = 34f; // px do desenho do balão ocupados pelo rabicho
        static readonly Vector2 ClientAt = new Vector2(-4.2f, -2.2f), BubbleAt = new Vector2(2.9f, 2.7f), BarAt = new Vector2(2.9f, 0.6f);
        static readonly Vector2 HaggleAt = new Vector2(0.9f, -0.35f), SellAt = new Vector2(2.9f, -0.35f), CancelAt = new Vector2(4.9f, -0.35f);
        static readonly Vector2 NoneAt = new Vector2(7.2f, -2.9f), SleepAt = new Vector2(2.9f, 1f), OfferedAt = new Vector2(-4.2f, -2.5f);
        // na tela, iguais nas duas salas
        static readonly Vector2 DoorAt = new Vector2(7.7f, -0.7f), DayAt = new Vector2(6.3f, 4.6f), CoinAt = new Vector2(7.4f, 4.6f), GoldAt = new Vector2(8.1f, 4.6f);

        Bench bench;
        Shop shop;
        Sounds sounds;

        bool open;
        float slide = 1f;

        Client state;
        float timer = 0.2f, walk, replyTime, pop, shake;
        int look = -1;
        readonly Sprite[] looks = new Sprite[4];
        SpriteRenderer client;

        Transform bubble, panel, closed, hud;
        TextMesh words, hint, door, day, gold;
        GameObject haggleButton, cancelButton, noneButton;
        SpriteRenderer zone, cursor;
        float barLength;
        int wrapAt;

        readonly SpriteRenderer[] potions = new SpriteRenderer[Shop.Capacity], corks = new SpriteRenderer[Shop.Capacity];
        readonly SpriteRenderer[] stars = new SpriteRenderer[Shop.Capacity * 3];
        int held = -1;

        readonly SpriteRenderer[] coins = new SpriteRenderer[8];
        readonly float[] coinAge = new float[8];
        float shownGold, goldDelay;
        int writtenGold = -1;

        SpriteRenderer dark;
        TextMesh newDay;
        float night = -1f;

        internal bool Holding => held >= 0;
        bool Busy => slide < 1f || night >= 0f;

        internal void Build(Bench owner)
        {
            bench = owner;
            shop = owner.shop;
            sounds = owner.sounds;
            transform.localPosition = new Vector2(RoomX, 0f);
            var cream = Art.Rgb(0xfff0d0);
            var ink = Art.Rgb(0x24120a);
            var sign = Art.Load("placa");

            bench.Put(Art.Load("loja"), Vector2.zero, Room, transform);
            for (int i = 0; i < looks.Length; i++) looks[i] = Art.Load("cliente" + i, 0.5f, 0f);
            client = bench.Put(looks[0], ClientAt, Person, transform);
            client.enabled = false;
            bench.Put(Art.Load("balcao", 0.5f, 0f), new Vector2(0f, -5f), Front, transform);

            bubble = Group("bubble", transform, BubbleAt);
            var balloon = Art.Load("balao");
            bench.Put(balloon, Vector2.zero, Panel, bubble);
            wrapAt = (int)(((balloon.texture.width - PaperLeft) / Art.ArtPpu - 0.6f) / (TextHeight * 0.55f));
            words = bench.Write("", new Vector2(PaperLeft / 2f / Art.ArtPpu, 0f), TextHeight, Label, ink, bubble);
            bubble.gameObject.SetActive(false);

            panel = Group("panel", transform, Vector2.zero);
            var ruler = Art.Load("regua");
            bench.Put(ruler, BarAt, Panel, panel);
            barLength = (ruler.texture.width - 16) / Art.ArtPpu;
            zone = bench.Put(Art.Box(1f, 0.3f, Art.Rgb(0x4f9e3a), 0), BarAt, Panel + 1, panel);
            cursor = bench.Put(Art.Box(0.14f, 0.7f, cream, 0), BarAt, Panel + 2, panel);
            haggleButton = Button(sign, "Negociar", HaggleAt, panel).transform.parent.gameObject;
            Button(sign, "Vender", SellAt, panel);
            cancelButton = Button(sign, "Cancelar", CancelAt, panel).transform.parent.gameObject;
            panel.gameObject.SetActive(false);

            noneButton = Button(sign, "Não tenho", NoneAt, transform, 0.26f).transform.parent.gameObject;
            noneButton.SetActive(false);

            closed = Group("closed", transform, Vector2.zero);
            bench.Write("Por hoje é só.", new Vector2(SleepAt.x, 2.2f), 0.6f, Label, cream, closed);
            Button(sign, "Dormir", SleepAt, closed);
            closed.gameObject.SetActive(false);

            var flask = Art.Load("frasco");
            var cork = Art.Load("frasco_topo");
            for (int i = 0; i < Shop.Capacity; i++)
            {
                potions[i] = bench.Put(flask, Slot(i), Item, transform);
                potions[i].transform.localScale = Vector3.one * Flask;
                corks[i] = bench.Put(cork, Vector2.zero, Item + 1, potions[i].transform);
                for (int s = 0; s < 3; s++)
                {
                    stars[i * 3 + s] = bench.Put(bench.starSprite, new Vector2((s - 1) * 0.2f, -0.6f) / Flask, Item + 2, potions[i].transform);
                    stars[i * 3 + s].transform.localScale = Vector3.one * (0.7f / Flask);
                }
            }

            hint = bench.Write("", new Vector2(0f, -4.6f), 0.3f, Label, cream, transform);

            hud = Group("hud", transform, new Vector2(-RoomX, 0f));
            door = Button(sign, "Loja", DoorAt, hud);
            var coin = Art.Load("moeda");
            day = bench.Write("Dia " + shop.Day, DayAt, 0.36f, Label, cream, hud);
            bench.Put(coin, CoinAt, Item, hud);
            gold = bench.Write("", GoldAt, 0.36f, Label, cream, hud);
            for (int i = 0; i < coins.Length; i++)
            {
                coins[i] = bench.Put(coin, Vector2.zero, Effects, transform);
                coins[i].enabled = false;
            }

            dark = bench.Put(Art.Box(40f, 24f, Color.black, 0), Vector2.zero, Dark, transform);
            newDay = bench.Write("", Vector2.zero, 1f, Dark + 1, cream, transform);
            dark.enabled = false;
            newDay.gameObject.SetActive(false);
            Refresh();
        }

        Transform Group(string name, Transform parent, Vector2 at)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            group.localPosition = at;
            return group;
        }

        TextMesh Button(Sprite sign, string text, Vector2 at, Transform parent, float height = 0.3f)
        {
            var button = Group(text, parent, at);
            bench.Put(sign, Vector2.zero, Item, button);
            return bench.Write(text, Vector2.zero, height, Label, Art.Rgb(0xfff0d0), button);
        }

        static Vector2 Slot(int i) => new Vector2(-1.9f + i, -2.9f);

        static bool Over(Vector2 p, Vector2 button) => Bench.InBox(p, button.x, button.y, 0.85f, 0.32f);

        // ---------- input ----------

        /// <summary>True when the click is not for the bench.</summary>
        internal bool Press(Vector2 mouse)
        {
            if (Busy) return true;
            if (Over(mouse - new Vector2(bench.cam.transform.position.x, 0f), DoorAt))
            {
                open = !open;
                slide = 0f;
                door.text = open ? "Bancada" : "Loja";
                sounds.Play(sounds.Pop);
                return true;
            }
            if (!open) return false;

            var p = mouse - new Vector2(RoomX, 0f);
            if (state == Client.Away && shop.ClientsLeft == 0)
            {
                if (Over(p, SleepAt)) { night = 0f; sounds.Play(sounds.Pop); }
                return true;
            }
            if (shop.Haggle != null)
            {
                if (Over(p, HaggleAt) && !shop.Haggle.Over) Strike();
                else if (Over(p, SellAt)) { Sell(); return true; }
                else if (Over(p, CancelAt) && shop.CanCancel)
                {
                    shop.Cancel();
                    panel.gameObject.SetActive(false);
                    Say(shop.Current.Text);
                    sounds.Play(sounds.Pop);
                    return true;
                }
            }
            if (state == Client.Waiting && Over(p, NoneAt))
            {
                shop.Dismiss();
                Leave("Que pena. Até mais.");
                sounds.Play(sounds.Pop);
                return true;
            }
            for (int i = 0; i < shop.Stock.Count; i++)
                if (shop.Stock[i] != shop.Offered && Bench.InBox(p, Slot(i).x, Slot(i).y - 0.1f, 0.48f, 0.75f))
                {
                    held = i;
                    Lift(i, Held);
                    break;
                }
            return true;
        }

        internal void Release(bool drop, Vector2 mouse)
        {
            if (held < 0) return;
            int i = held;
            held = -1;
            Lift(i, Item);
            var at = mouse - new Vector2(RoomX, 0f);
            if (!drop || state != Client.Waiting || shop.Haggle != null || !Bench.InBox(at, ClientAt.x, 0f, 2.2f, 2.8f)) return;

            switch (shop.Offer(shop.Stock[i]))
            {
                case OfferResult.Accepted:
                    replyTime = 0f;
                    panel.gameObject.SetActive(true);
                    haggleButton.SetActive(true);
                    cancelButton.SetActive(true);
                    DrawHaggle();
                    SayPrice();
                    sounds.Play(sounds.Pop, 0.6f);
                    break;
                case OfferResult.Refused:
                    replyTime = 2.2f;
                    Say("Isso não resolve o meu problema.");
                    sounds.Play(sounds.Puff, 0.25f);
                    break;
                default:
                    Leave("Vou procurar em outro lugar.");
                    sounds.Play(sounds.Puff, 0.25f);
                    break;
            }
        }

        void Lift(int i, int order)
        {
            potions[i].sortingOrder = order;
            corks[i].sortingOrder = order + 1;
            for (int s = 0; s < 3; s++) stars[i * 3 + s].sortingOrder = order + 2;
        }

        void Strike()
        {
            bool hit = shop.Haggle.Strike();
            if (hit)
            {
                pop = 1f;
                sounds.Play(sounds.Ting);
            }
            else
            {
                shake = 1f;
                sounds.Play(sounds.Puff, 0.35f);
            }
            cancelButton.SetActive(shop.CanCancel);
            haggleButton.SetActive(!shop.Haggle.Over);
            DrawHaggle();
            SayPrice(hit ? "Está bem. " : "Assim não! ");
        }

        void Sell()
        {
            shop.Sell();
            bench.StockChanged();
            for (int i = 0; i < coins.Length; i++) coinAge[i] = -0.07f * i;
            goldDelay = 0.6f;
            Leave("Muito obrigado!");
            sounds.Play(sounds.Chime, 0.5f);
        }

        void Leave(string farewell)
        {
            panel.gameObject.SetActive(false);
            Say(farewell);
            state = Client.Leaving;
            walk = -1.4f / WalkTime; // fala antes de sair
        }

        // ---------- bubble ----------

        void SayPrice(string reaction = "")
        {
            var haggle = shop.Haggle;
            string text = "Pago " + haggle.Price + " moedas.";
            if (shop.Offered.EffectName == shop.Current.Also) text = "Serve, mas não é bem o que eu queria. " + text;
            else if (!haggle.Over) text = reaction + text;
            if (haggle.Over) text += " Fechado nesse preço!";
            Say(text);
        }

        void Say(string text)
        {
            words.text = Wrap(text, wrapAt);
            bubble.gameObject.SetActive(true);
        }

        // TextMesh não quebra linha sozinho
        static string Wrap(string text, int width)
        {
            var result = new StringBuilder();
            int line = 0;
            foreach (var word in text.Split(' '))
            {
                if (line > 0 && line + 1 + word.Length > width) { result.Append('\n'); line = 0; }
                else if (line > 0) { result.Append(' '); line++; }
                result.Append(word);
                line += word.Length;
            }
            return result.ToString();
        }

        // ---------- frame ----------

        internal void Refresh()
        {
            for (int i = 0; i < Shop.Capacity; i++)
            {
                bool there = i < shop.Stock.Count;
                potions[i].enabled = corks[i].enabled = there;
                // uma poção que chega da bancada não tira da mão a que o jogador segura
                if (i != held) potions[i].transform.localPosition = there && shop.Stock[i] == shop.Offered ? OfferedAt : Slot(i);
                if (there) potions[i].color = Bench.PotionColor(shop.Stock[i].EffectName);
                for (int s = 0; s < 3; s++)
                {
                    stars[i * 3 + s].enabled = there;
                    if (there) stars[i * 3 + s].color = Bench.StarColor(s < shop.Stock[i].Stars);
                }
            }
        }

        internal void Tick(Vector2 mouse, float dt)
        {
            if (slide < 1f)
            {
                slide = Mathf.Min(1f, slide + Time.unscaledDeltaTime / SlideTime);
                float x = Mathf.Lerp(open ? 0f : RoomX, open ? RoomX : 0f, Mathf.SmoothStep(0f, 1f, slide));
                bench.cam.transform.position = new Vector3(x, 0f, -10f);
            }
            hud.localPosition = new Vector2(bench.cam.transform.position.x - RoomX, 0f);
            UpdateGold(dt);
            UpdateNight(dt);
            // a loja para enquanto o jogador está na bancada
            if (!open) return;
            UpdateClient(dt);
            UpdatePotions(mouse - new Vector2(RoomX, 0f), dt);
            if (shop.Haggle != null && !Busy)
            {
                shop.Haggle.Tick(dt);
                DrawHaggle();
            }
            noneButton.SetActive(state == Client.Waiting);
            UpdateHint();
        }

        void UpdateClient(float dt)
        {
            if (state == Client.Away)
            {
                closed.gameObject.SetActive(shop.ClientsLeft == 0);
                if (shop.ClientsLeft == 0 || (timer -= dt) > 0f) return;
                shop.SonoKnown = bench.SonoDiscovered;
                shop.NextClient();
                look = look < 0 ? Random.Range(0, looks.Length) : (look + Random.Range(1, looks.Length)) % looks.Length;
                client.sprite = looks[look];
                client.enabled = true;
                state = Client.Arriving;
                walk = 0f;
            }

            float bob = 0f, at = 1f;
            if (state == Client.Arriving)
            {
                walk = Mathf.Min(1f, walk + dt / WalkTime);
                at = bob = walk;
                if (walk >= 1f) { state = Client.Waiting; Say(shop.Current.Text); }
            }
            else if (state == Client.Leaving)
            {
                walk += dt / WalkTime;
                if (walk > 0f)
                {
                    bubble.gameObject.SetActive(false);
                    at = 1f - Mathf.Clamp01(walk);
                    bob = walk;
                }
                if (walk >= 1f) { client.enabled = false; state = Client.Away; timer = 1f; }
            }
            else if (replyTime > 0f && (replyTime -= dt) <= 0f && shop.Haggle == null) Say(shop.Current.Text);

            client.transform.localPosition = new Vector2(Mathf.Lerp(-11.5f, ClientAt.x, Mathf.SmoothStep(0f, 1f, at)),
                ClientAt.y + Mathf.Abs(Mathf.Sin(bob * 12.57f)) * 0.12f);

            pop = Mathf.Max(0f, pop - dt * 4f);
            shake = Mathf.Max(0f, shake - dt * 3f);
            words.transform.localScale = Vector3.one * (1f + 0.06f * pop);
            bubble.localPosition = BubbleAt + new Vector2(Mathf.Sin(shake * 25f) * 0.15f * shake, 0f);
        }

        void UpdatePotions(Vector2 mouse, float dt)
        {
            for (int i = 0; i < shop.Stock.Count; i++)
            {
                var home = i == held ? mouse : shop.Stock[i] == shop.Offered ? OfferedAt : Slot(i);
                potions[i].transform.localPosition = Vector2.Lerp(potions[i].transform.localPosition, home, Bench.Smooth(i == held ? 25f : 12f, dt));
            }
        }

        void DrawHaggle()
        {
            var haggle = shop.Haggle;
            zone.enabled = cursor.enabled = !haggle.Over;
            zone.transform.localPosition = BarAt + new Vector2((haggle.ZoneCentre - 0.5f) * barLength, 0f);
            zone.transform.localScale = new Vector3(haggle.ZoneWidth * barLength, 1f, 1f);
            cursor.transform.localPosition = BarAt + new Vector2((haggle.Cursor - 0.5f) * barLength, 0f);
        }

        void UpdateGold(float dt)
        {
            for (int i = 0; i < coins.Length; i++)
            {
                if (goldDelay <= 0f && !coins[i].enabled) continue;
                coinAge[i] += dt;
                float t = Mathf.Clamp01(coinAge[i] / 0.6f);
                coins[i].enabled = coinAge[i] > 0f && t < 1f;
                var path = Vector2.Lerp(OfferedAt, CoinAt, Mathf.SmoothStep(0f, 1f, t));
                coins[i].transform.localPosition = path + new Vector2(0f, Mathf.Sin(t * Mathf.PI) * 1.2f);
            }
            if (goldDelay > 0f) goldDelay -= dt;
            else if (shownGold < shop.Gold) shownGold = Mathf.Min(shop.Gold, shownGold + Mathf.Max(20f, (shop.Gold - shownGold) * 4f) * dt);
            int whole = Mathf.RoundToInt(shownGold);
            if (whole == writtenGold) return;
            writtenGold = whole;
            gold.text = whole.ToString();
        }

        void UpdateNight(float dt)
        {
            if (night < 0f) return;
            float before = night;
            night += dt;
            if (before < 0.5f && night >= 0.5f)
            {
                shop.Sleep();
                state = Client.Away;
                timer = 1.8f;
                day.text = newDay.text = "Dia " + shop.Day;
                closed.gameObject.SetActive(false);
                newDay.gameObject.SetActive(true);
            }
            if (night >= 1.5f) newDay.gameObject.SetActive(false);
            dark.enabled = night < 2f;
            dark.color = new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Min(night, 2f - night) * 2f));
            if (night >= 2f) night = -1f;
        }

        void UpdateHint()
        {
            string text;
            if (held >= 0) text = "Entregue ao cliente";
            else if (state == Client.Away && shop.ClientsLeft == 0) text = "Clique em Dormir para começar o próximo dia";
            else if (shop.Haggle != null)
                text = shop.Haggle.Over ? "Clique em Vender para fechar" : "Acerte o verde para subir o preço, ou venda já";
            else if (shop.Stock.Count == 0) text = "Sem poções: volte à bancada";
            else if (state == Client.Waiting) text = "Arraste uma poção até o cliente";
            else text = "Espere o cliente";
            if (hint.text != text) hint.text = text;
        }
    }
}
