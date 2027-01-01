using System.Collections.Generic;
using RaizEFrasco.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using N = System.Numerics.Vector2;

namespace RaizEFrasco.View
{
    public sealed class Bench : MonoBehaviour
    {
        enum Hold { None, Ingredient, Contents, Pestle, Spoon, Bellows }

        // sorting orders
        const int Board = 0, Furniture = 5, Inner = 6, Surface = 7, Detail = 9, Item = 12, Tools = 14, Label = 16, Effects = 30, Held = 40, Banner = 50;

        const float MapScale = 0.5f, ShelfFlask = 0.66f, PotionSize = 1.25f;
        static readonly Vector2 MapCentre = new Vector2(-5.3f, 2.1f);
        static readonly Vector2 MortarAt = new Vector2(-5.6f, -1.9f);
        static readonly Vector2 PestleRest = new Vector2(-3.75f, -3.2f);
        static readonly Vector2 CauldronAt = new Vector2(0.06f, -0.4f);
        const float FoldsBottom = -3.25f, FoldsHeight = 104f / Art.ArtPpu;
        const float BellowsX = 5.7f, HandleTop = -1.7f, Stroke = 1.2f, FireY = -3.1f;
        static readonly Vector2 HeatAt = new Vector2(2.85f, -2.1f);
        static readonly Vector2 SignAt = new Vector2(-2.75f, -4.05f), ClearAt = new Vector2(-5.6f, -4.05f);
        static readonly Vector2 SpoonRest = CauldronAt + new Vector2(0.6f, 0f);
        static readonly Color Water = Art.Rgb(0x4a7f8c);

        static readonly Ingredient[] Plants = { Ingredient.Pimenta, Ingredient.Barbatimao, Ingredient.Maracuja, Ingredient.Embauba };
        static readonly int[] PlantHex = { 0xd03a2a, 0x9a5b34, 0xe8b52e, 0x6f9e4c };

        readonly Brew brew = new Brew();
        internal readonly Shop shop = new Shop(new System.Random());
        readonly Grinder grinder = new Grinder();
        readonly List<N> preview = new List<N>(64);

        internal Camera cam;
        internal Sounds sounds;
        Counter counter;
        Forest forest;
        Font font;
        Material unlit;
        Sprite dotSprite;
        internal Sprite starSprite;
        readonly Sprite[] plantSprites = new Sprite[4];

        Hold hold;
        Vector2 mouse, lastMouse;

        // ingredient copy in the hand
        SpriteRenderer ghost;
        int ghostPlant;
        bool ghostReturning;
        Vector2 ghostVelocity;

        // mortar
        int mortarPlant = -1;
        Transform contents;
        readonly SpriteRenderer[] pieces = new SpriteRenderer[16];
        readonly float[] hop = new float[16];
        SpriteRenderer powder;
        Transform bowl, pestle;
        Vector2 nudge;
        bool engaged;

        // cauldron
        Transform spoon;
        SpriteRenderer liquid, foam, glow;
        Sprite bubbleSprite;
        float foamWait;
        Color liquidTarget = Water;
        readonly SpriteRenderer[] swirl = new SpriteRenderer[8];
        readonly SpriteRenderer[] ripples = new SpriteRenderer[6];
        readonly float[] rippleAge = new float[6];
        int nextRipple;
        float swirlAngle, swirlSpeed, rippleWait, bubbleWait;

        // bellows
        Transform handle, folds;
        float squeeze, squeezeTarget, sparkWait, emberWait;
        SpriteRenderer heatFill, fire, fireGlow;
        Sprite glowSprite;

        // map
        Transform marker;
        readonly GameObject[] effectViews = new GameObject[3];
        readonly float[] effectPop = new float[3];
        GameObject unknownHint;
        readonly SpriteRenderer[] pathDots = new SpriteRenderer[200];
        int dotsUsed;

        // feedback
        struct Particle
        {
            public SpriteRenderer View;
            public Vector2 Velocity;
            public float Gravity, Life, MaxLife, Size, Grow, Alpha;
        }
        readonly Particle[] particles = new Particle[90];
        int nextParticle;
        TextMesh hint, notice, discovery, potionText;
        float noticeTime, discoveryTime, potionTime = -1f, pauseUntil;
        GameObject potionBanner;
        SpriteRenderer potion, potionCork;
        readonly SpriteRenderer[] bannerStars = new SpriteRenderer[3];

        // finished row
        readonly SpriteRenderer[] shelfPotions = new SpriteRenderer[8], shelfCorks = new SpriteRenderer[8];
        readonly SpriteRenderer[] shelfStars = new SpriteRenderer[24];
        BrewResult flying; // poção pronta ainda a caminho da prateleira

        // shortcut: monta a bancada em qualquer cena, trocar por cena própria quando o jogo tiver outras telas
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() => new GameObject("Bancada").AddComponent<Bench>();

        void Awake()
        {
            cam = Camera.main;
            if (cam == null) cam = new GameObject("Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            cam.orthographic = true;
            cam.transform.SetPositionAndRotation(new Vector3(0f, 0f, -10f), Quaternion.identity);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Art.Rgb(0x2a1a12);
            if (FindAnyObjectByType<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();

            sounds = new Sounds(gameObject);
            font = Resources.Load<Font>("Bancada/VT323");
            // o material padrão do modelo 2D fica preto em cena sem luz
            var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            unlit = new Material(shader != null ? shader : Shader.Find("Sprites/Default"));
            dotSprite = Art.Ellipse(0.25f, 0.25f, Color.white, Art.ArtPpu);
            starSprite = Art.Star();

            Put(Art.Load("fundo"), Vector2.zero, Board);
            BuildMap();
            BuildShelf();
            BuildMortar();
            BuildCauldron();
            BuildBellows();
            BuildFeedback();
            counter = new GameObject("Loja").AddComponent<Counter>();
            counter.Build(this);
            forest = new GameObject("Mata").AddComponent<Forest>();
            forest.Build(this);
        }

        internal bool SonoDiscovered => brew.Effects[2].Discovered;

        // ---------- construction ----------

        internal SpriteRenderer Put(Sprite sprite, Vector2 at, int order, Transform parent = null)
        {
            var renderer = new GameObject("s").AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(parent != null ? parent : transform, false);
            renderer.transform.localPosition = at;
            renderer.sprite = sprite;
            renderer.sharedMaterial = unlit;
            renderer.sortingOrder = order;
            return renderer;
        }

        internal TextMesh Write(string text, Vector2 at, float height, int order, Color color, Transform parent = null)
        {
            var mesh = new GameObject("t").AddComponent<TextMesh>();
            mesh.transform.SetParent(parent != null ? parent : transform, false);
            mesh.transform.localPosition = at;
            mesh.font = font;
            mesh.fontSize = 64;
            mesh.characterSize = height * 1.35f * 10f / 64f; // a VT323 é miúda para o corpo dela
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.color = color.linear; // o texto não passa pela correção de cor dos sprites
            mesh.text = text;
            var renderer = mesh.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = font.material;
            renderer.sortingOrder = order;
            return mesh;
        }

        static Vector2 OnMap(N p) => MapCentre + new Vector2(p.X, p.Y) * MapScale;

        void BuildMap()
        {
            var ink = Art.Rgb(0x24120a);
            Put(Art.Load("mapa"), MapCentre, Furniture);
            Put(Art.Ring(0.3f, 0.3f, ink, Art.ArtPpu), MapCentre, Detail);

            Color[] colors = { Art.Rgb(0x9c2c10), Art.Rgb(0x23591f), Art.Rgb(0x4c2c80) };
            for (int i = 0; i < 3; i++)
            {
                var view = new GameObject("effect");
                view.transform.SetParent(transform, false);
                view.transform.localPosition = OnMap(brew.Effects[i].Position);
                float outer = Effect.Radius * 2f * MapScale;
                var fill = Put(Art.Ellipse(outer, outer, Color.white, Art.ArtPpu), Vector2.zero, Surface, view.transform);
                fill.color = new Color(colors[i].r, colors[i].g, colors[i].b, 0.35f);
                Put(Art.Ring(outer, outer, colors[i], Art.ArtPpu), Vector2.zero, Detail, view.transform);
                Put(Art.Ellipse(0.16f, 0.16f, colors[i], Art.ArtPpu), Vector2.zero, Detail, view.transform);
                Write(brew.Effects[i].Name, new Vector2(0f, -0.48f), 0.32f, Label, ink, view.transform);
                view.SetActive(brew.Effects[i].Discovered);
                effectViews[i] = view;
            }
            unknownHint = Write("?", OnMap(new N(0.4f, -2.6f)), 0.6f, Label, ink).gameObject;

            for (int i = 0; i < pathDots.Length; i++)
            {
                pathDots[i] = Put(dotSprite, MapCentre, Item - 1);
                pathDots[i].transform.localScale = Vector3.one * 0.35f;
                pathDots[i].enabled = false;
            }
            marker = Put(Art.Load("marcador", 0.5f, 0.33f), MapCentre, Item).transform;
        }

        static Vector2 ShelfSlot(int i) => new Vector2(-0.05f + i * 1.5f, 3.95f);
        static Vector2 RowSlot(int i) => new Vector2(-0.35f + i * 0.73f, 1.35f);

        void BuildShelf()
        {
            string[] names = { "pimenta", "barbatimao", "maracuja", "embauba" };
            for (int i = 0; i < 4; i++) plantSprites[i] = Art.Load(names[i]);
            var plank = Art.Load("prateleira");
            Put(plank, new Vector2(2.2f, 3.1f), Furniture);
            var cream = Art.Rgb(0xf0dfc0);
            for (int i = 0; i < 4; i++)
            {
                Put(plantSprites[i], ShelfSlot(i), Item);
                Write(Plants[i].Name.Replace("-", "-\n"), ShelfSlot(i) + new Vector2(0f, i == 0 ? -1.27f : -1.15f), 0.25f, Label, cream);
            }
            Put(plank, new Vector2(2.2f, 0.75f), Furniture);
            var flask = Art.Load("frasco");
            var cork = Art.Load("frasco_topo");
            for (int i = 0; i < 8; i++)
            {
                shelfPotions[i] = Put(flask, RowSlot(i), Item);
                shelfPotions[i].enabled = false;
                shelfCorks[i] = Put(cork, Vector2.zero, Item + 1, shelfPotions[i].transform);
                shelfCorks[i].enabled = false;
                shelfPotions[i].transform.localScale = Vector3.one * ShelfFlask;
                for (int s = 0; s < 3; s++)
                {
                    shelfStars[i * 3 + s] = Put(starSprite, RowSlot(i) + new Vector2((s - 1) * 0.2f, -0.6f), Item + 2);
                    shelfStars[i * 3 + s].enabled = false;
                    shelfStars[i * 3 + s].transform.localScale = Vector3.one * 0.7f;
                }
            }
            ghost = Put(plantSprites[0], Vector2.zero, Held);
            ghost.enabled = false;
        }

        void BuildMortar()
        {
            bowl = new GameObject("bowl").transform;
            bowl.SetParent(transform, false);
            bowl.localPosition = MortarAt;
            Put(Art.Load("pilao", 0.5f, 0.76f), Vector2.zero, Furniture, bowl);

            contents = new GameObject("contents").transform;
            contents.SetParent(transform, false);
            contents.localPosition = MortarAt;
            powder = Put(Art.Ellipse(1.6f, 0.5f, Color.white, Art.ArtPpu), Vector2.zero, Detail, contents);
            for (int i = 0; i < pieces.Length; i++) pieces[i] = Put(dotSprite, Vector2.zero, Item, contents);

            pestle = Put(Art.Load("socador", 0.16f, 0.14f), PestleRest, Tools).transform;
        }

        void BuildCauldron()
        {
            // o centro da boca fica 16 px abaixo do topo do desenho
            const float mouth = 1f - 16.5f / 121f;
            Put(Art.Load("caldeirao", 0.5f, mouth), CauldronAt, Furniture);
            fire = Put(Art.Load("fogo", 0.5f, mouth), CauldronAt, Inner);
            liquid = Put(Art.Load("liquido"), CauldronAt, Surface);
            liquid.color = Water;
            foam = Put(Art.Load("espuma"), CauldronAt, Surface + 1);
            bubbleSprite = Art.Load("bolha");
            glowSprite = Art.Load("brilho");
            glow = Glow(CauldronAt + new Vector2(0f, 0.35f), 4.2f, 1.9f, Detail);
            // abaixo das placas e da barra de calor (Item), acima da panela
            fireGlow = Glow(new Vector2(CauldronAt.x, FireY), 5f, 2.2f, Item - 1);
            var ring = Art.Ring(0.9f, 0.27f, Color.white, Art.ArtPpu);
            for (int i = 0; i < ripples.Length; i++) { ripples[i] = Put(ring, CauldronAt, Detail); ripples[i].enabled = false; rippleAge[i] = 1f; }
            for (int i = 0; i < swirl.Length; i++)
            {
                swirl[i] = Put(dotSprite, CauldronAt, Detail);
                swirl[i].transform.localScale = new Vector3(0.9f, 0.4f, 1f);
            }
            spoon = Put(Art.Load("colher", 0.33f, 0.17f), SpoonRest, Tools).transform;

            var sign = Art.Load("placa");
            Put(sign, SignAt, Item);
            Put(sign, ClearAt, Item);
            Write("Limpar", ClearAt, 0.3f, Label, Art.Rgb(0xfff0d0));
            Write("Esvaziar", SignAt, 0.3f, Label, Art.Rgb(0xfff0d0));

            Put(Art.Load("calor"), HeatAt, Item);
            heatFill = Put(Art.Box(0.25f, 2f, Color.white, 0), HeatAt, Item + 1);
            Write("Calor", HeatAt + new Vector2(0f, 1.3f), 0.24f, Label, Art.Rgb(0xf0dfc0));
        }

        SpriteRenderer Glow(Vector2 at, float width, float height, int order)
        {
            var view = Put(glowSprite, at, order);
            view.transform.localScale = new Vector3(width * Art.ArtPpu / glowSprite.texture.width, height * Art.ArtPpu / glowSprite.texture.height, 1f);
            return view;
        }

        void BuildBellows()
        {
            var board = Art.Load("fole_tabua");
            Put(Art.Load("fole_bico"), new Vector2(BellowsX - 1.55f, -3.3f), Furniture);
            Put(board, new Vector2(BellowsX, -3.35f), Furniture + 2);
            folds = Put(Art.Load("fole_couro", 0.5f, 0f), new Vector2(BellowsX, FoldsBottom), Furniture + 1).transform;
            handle = new GameObject("handle").transform;
            handle.SetParent(transform, false);
            Put(Art.Load("fole_pega"), new Vector2(0f, 0.32f), Furniture + 2, handle);
            Put(board, Vector2.zero, Furniture + 3, handle);
            Write("Fole", new Vector2(BellowsX, -3.95f), 0.26f, Label, Art.Rgb(0xf0dfc0));
            MoveBellows();
        }

        void BuildFeedback()
        {
            var cream = Art.Rgb(0xfff0d0);
            for (int i = 0; i < particles.Length; i++)
            {
                particles[i].View = Put(dotSprite, Vector2.zero, Effects);
                particles[i].View.enabled = false;
            }
            hint = Write("", new Vector2(0f, -4.6f), 0.3f, Label, cream);
            notice = Write("Nada aqui: leve a poção até um círculo", new Vector2(5f, 0.1f), 0.32f, Banner + 1, cream);
            discovery = Write("", new Vector2(-5.3f, 4.3f), 0.4f, Banner + 1, Art.Rgb(0x24120a));
            notice.gameObject.SetActive(false);
            discovery.gameObject.SetActive(false);

            potionBanner = new GameObject("banner");
            potionBanner.transform.SetParent(transform, false);
            potionBanner.transform.localPosition = new Vector2(CauldronAt.x + 1.1f, 1.5f);
            Put(Art.Load("faixa"), Vector2.zero, Banner, potionBanner.transform);
            potionText = Write("", new Vector2(-0.7f, 0f), 0.4f, Banner + 1, cream, potionBanner.transform);
            for (int s = 0; s < 3; s++) bannerStars[s] = Put(starSprite, new Vector2(1.6f + s * 0.4f, 0f), Banner + 2, potionBanner.transform);
            potionBanner.SetActive(false);
            potion = Put(Art.Load("frasco"), CauldronAt, Banner + 3);
            potionCork = Put(Art.Load("frasco_topo"), Vector2.zero, Banner + 4, potion.transform);
            potion.enabled = potionCork.enabled = false;
        }

        internal Transform Group(string name, Transform parent, Vector2 at)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            group.localPosition = at;
            return group;
        }

        internal TextMesh Button(Sprite sign, string text, Vector2 at, Transform parent, float height = 0.3f)
        {
            var button = Group(text, parent, at);
            Put(sign, Vector2.zero, Item, button);
            return Write(text, Vector2.zero, height, Label, Art.Rgb(0xfff0d0), button);
        }

        internal void EnterForest()
        {
            sounds.Grit.volume = sounds.Bubble.volume = sounds.Whoosh.volume = 0f;
            counter.ShowHud(false);
            forest.Open();
        }

        internal void LeaveForest()
        {
            counter.ShowHud(true);
            StockChanged();
        }

        // ---------- frame ----------

        internal static float Smooth(float rate, float dt) => 1f - Mathf.Exp(-rate * dt);

        static Vector2 ClampEllipse(Vector2 p, Vector2 centre, float rx, float ry)
        {
            var d = p - centre;
            float k = Mathf.Sqrt(d.x * d.x / (rx * rx) + d.y * d.y / (ry * ry));
            return k > 1f ? centre + d / k : p;
        }

        internal static bool InBox(Vector2 p, float x, float y, float halfWidth, float halfHeight) =>
            Mathf.Abs(p.x - x) <= halfWidth && Mathf.Abs(p.y - y) <= halfHeight;

        static bool OverCauldron(Vector2 p) => InBox(p, CauldronAt.x, -1.1f, 2f, 1.6f);
        static bool OverMortar(Vector2 p) => InBox(p, MortarAt.x, MortarAt.y - 0.1f, 1.5f, 1.1f);

        void Update()
        {
            if (pauseUntil > 0f && Time.unscaledTime >= pauseUntil) { pauseUntil = 0f; Time.timeScale = 1f; }
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            cam.orthographicSize = 5f * Mathf.Max(1f, 16f / 9f / cam.aspect);

            var device = Mouse.current;
            if (device != null)
            {
                Vector2 screen = device.position.ReadValue();
                mouse = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 10f));
            }
            // na mata, a bancada e a loja ficam paradas
            if (forest.Active) { forest.Tick(mouse, dt); return; }
            if (device != null)
            {
                if (device.leftButton.wasPressedThisFrame) Press();
                if ((hold != Hold.None || counter.Holding) && (!device.leftButton.isPressed || device.leftButton.wasReleasedThisFrame)) Release(true);
            }

            UpdateGhost(dt);
            UpdateMortar(dt);
            UpdateCauldron(dt);
            UpdateBellows(dt);
            UpdateMap(dt);
            UpdateFeedback(dt);
            UpdateHint();
            counter.Tick(mouse, dt);
            lastMouse = mouse;
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused && sounds != null) Release(false);
        }

        void OnDestroy() => Time.timeScale = 1f;

        void Press()
        {
            if (hold != Hold.None || counter.Press(mouse)) return;
            lastMouse = mouse;
            engaged = false;
            for (int i = 0; i < 4; i++)
            {
                if (!InBox(mouse, ShelfSlot(i).x, ShelfSlot(i).y - 0.3f, 1.15f, 0.9f)) continue;
                hold = Hold.Ingredient;
                ghostPlant = i;
                ghostReturning = false;
                ghostVelocity = Vector2.zero;
                ghost.sprite = plantSprites[i];
                ghost.transform.position = ShelfSlot(i);
                ghost.enabled = true;
                return;
            }
            Vector2 head = pestle.position;
            if (InBox(mouse, head.x + 0.5f, head.y + 0.6f, 0.75f, 0.85f)) hold = Hold.Pestle;
            else if (mortarPlant >= 0 && ClampEllipse(mouse, MortarAt, 1.3f, 0.75f) == mouse) { hold = Hold.Contents; SetContentsOrder(Held); }
            else if (InBox(mouse, ClearAt.x, ClearAt.y, 0.8f, 0.3f))
            {
                if (mortarPlant < 0) return;
                Burst(MortarAt, Art.Rgb(PlantHex[mortarPlant]), 12, 2.5f, 8f, 0.45f);
                mortarPlant = -1;
                grinder.Reset();
                sounds.Play(sounds.Pop);
            }
            else if (InBox(mouse, SignAt.x, SignAt.y, 0.8f, 0.3f))
            {
                brew.Empty();
                liquidTarget = Water;
                Splash(Water, 8);
                sounds.Play(sounds.Plop);
            }
            else if (InBox(mouse, BellowsX, handle.position.y + 0.1f, 1.3f, 0.7f))
            {
                if (shop.Stock.Count + (flying != null ? 1 : 0) >= Shop.Capacity) ShowNotice("Prateleira cheia: venda uma poção na loja");
                else { hold = Hold.Bellows; squeezeTarget = squeeze; }
            }
            else if (OverCauldron(mouse)) hold = Hold.Spoon;
        }

        // drop == false when the hand is taken away (focus lost): everything goes back
        void Release(bool drop)
        {
            if (hold == Hold.Ingredient)
            {
                if (drop && OverCauldron(mouse)) { AddToCauldron(ghostPlant, 0f); ghost.enabled = false; }
                else if (drop && mortarPlant < 0 && OverMortar(mouse))
                {
                    mortarPlant = ghostPlant;
                    grinder.Reset();
                    contents.position = mouse;
                    ghost.enabled = false;
                    sounds.Play(sounds.Pop);
                }
                else ghostReturning = true;
            }
            else if (hold == Hold.Contents)
            {
                SetContentsOrder(0);
                if (drop && OverCauldron(mouse))
                {
                    AddToCauldron(mortarPlant, grinder.Grind);
                    mortarPlant = -1;
                    grinder.Reset();
                    contents.position = MortarAt;
                }
            }
            hold = Hold.None;
            counter.Release(drop, mouse);
        }

        void SetContentsOrder(int lift)
        {
            powder.sortingOrder = lift + Detail;
            foreach (var piece in pieces) piece.sortingOrder = lift + Item;
        }

        void AddToCauldron(int plant, float grind)
        {
            brew.Add(Plants[plant], grind);
            var color = Art.Rgb(PlantHex[plant]);
            liquidTarget = Color.Lerp(liquidTarget, color, 0.85f);
            Splash(color, 16);
            SpawnRipple(CauldronAt);
            sounds.Play(sounds.Plop, 0.6f);
        }

        void UpdateGhost(float dt)
        {
            if (!ghost.enabled) return;
            Vector2 at = ghost.transform.position;
            var target = ghostReturning ? ShelfSlot(ghostPlant) : mouse;
            for (float left = dt; left > 0f; left -= 1f / 240f)
            {
                float step = Mathf.Min(left, 1f / 240f);
                ghostVelocity += ((target - at) * 600f - ghostVelocity * 36f) * step;
                at += ghostVelocity * step;
            }
            ghost.transform.position = at;
            var tilt = Quaternion.Euler(0f, 0f, Mathf.Clamp(-ghostVelocity.x * 4f, -35f, 35f));
            ghost.transform.rotation = Quaternion.Lerp(ghost.transform.rotation, tilt, Smooth(15f, dt));
            if (ghostReturning && (at - target).sqrMagnitude < 0.02f) ghost.enabled = false;
        }

        // moves a held tool towards the hand and returns how far it worked this frame
        float DragTool(Transform tool, Vector2 target, float dt)
        {
            Vector2 before = tool.position;
            var after = Vector2.Lerp(before, target, Smooth(35f, dt));
            tool.position = after;
            // the first trip from where it was to under the hand is not work
            if (engaged) return (after - before).magnitude;
            engaged = (after - target).sqrMagnitude < 0.04f;
            return 0f;
        }

        void UpdateMortar(float dt)
        {
            float travel = 0f;
            Vector2 before = pestle.position;
            if (hold == Hold.Pestle) travel = DragTool(pestle, ClampEllipse(mouse, MortarAt, 0.85f, 0.35f), dt);
            else pestle.position = Vector2.Lerp(before, PestleRest, Smooth(10f, dt));

            float speed = dt > 0f ? travel / dt : 0f;
            bool working = mortarPlant >= 0 && travel > 0f;
            if (working)
            {
                float was = grinder.Grind;
                grinder.AddWork(travel);
                nudge = Vector2.ClampMagnitude(nudge + ((Vector2)pestle.position - before) * 0.12f, 0.1f);
                if (speed > 3f)
                {
                    int i = Random.Range(0, pieces.Length);
                    if (hop[i] <= 0f) hop[i] = Mathf.Min(0.35f, speed * 0.03f);
                }
                if (was < 1f && grinder.Grind >= 1f)
                {
                    sounds.Play(sounds.Pop, 0.6f);
                    sounds.Play(sounds.Ting, 0.3f);
                    Burst(MortarAt, Art.Rgb(PlantHex[mortarPlant]), 14, 2.5f, 8f, 0.45f);
                }
            }
            Fade(sounds.Grit, working ? Mathf.Clamp01(speed / 8f) * 0.35f : 0f, 25f);

            nudge *= Mathf.Exp(-14f * dt);
            bowl.position = MortarAt + nudge;
            var home = hold == Hold.Contents ? mouse : MortarAt + nudge;
            contents.position = Vector2.Lerp(contents.position, home, Smooth(hold == Hold.Contents ? 22f : 16f, dt));
            DrawContents(dt);
        }

        void DrawContents(float dt)
        {
            float grind = grinder.Grind;
            bool full = mortarPlant >= 0;
            var color = full ? Art.Rgb(PlantHex[mortarPlant]) : Color.white;
            bool whole = grind < 0.12f;
            int shown = !full ? 0 : whole ? 1 : 5 + Mathf.RoundToInt(grind * 11f);
            float size = whole ? 0.8f : Mathf.Lerp(1.9f, 0.55f, grind);
            powder.enabled = full && grind > 0.3f;
            powder.color = new Color(color.r, color.g, color.b, Mathf.InverseLerp(0.3f, 1f, grind));
            for (int i = 0; i < pieces.Length; i++)
            {
                var piece = pieces[i];
                piece.enabled = i < shown;
                hop[i] = Mathf.Max(0f, hop[i] - dt * 1.4f);
                piece.sprite = full && whole ? plantSprites[mortarPlant] : dotSprite;
                piece.color = full && whole ? Color.white : Color.Lerp(color, i % 2 == 0 ? Color.white : Color.black, 0.15f);
                // golden-angle scatter keeps the pieces spread without overlap
                float angle = i * 2.4f, radius = whole ? 0f : Mathf.Sqrt((i + 0.5f) / pieces.Length);
                piece.transform.localPosition = new Vector3(Mathf.Cos(angle) * radius * 0.72f, Mathf.Sin(angle) * radius * 0.2f + Mathf.Sin(hop[i] / 0.35f * Mathf.PI) * hop[i], 0f);
                piece.transform.localScale = Vector3.one * size;
            }
        }

        static void Fade(AudioSource source, float volume, float rate) =>
            source.volume = Mathf.Lerp(source.volume, volume, Smooth(rate, Time.unscaledDeltaTime));

        void UpdateCauldron(float dt)
        {
            Vector2 before = spoon.position;
            float travel = 0f;
            if (hold == Hold.Spoon) travel = DragTool(spoon, ClampEllipse(mouse, CauldronAt, 1.15f, 0.2f), dt);
            else spoon.position = Vector2.Lerp(before, SpoonRest, Smooth(5f, dt));
            float speed = dt > 0f ? travel / dt : 0f;
            brew.Stir(travel * 0.35f);

            if (dt > 0f)
            {
                Vector2 now = spoon.position;
                var a = before - CauldronAt;
                var b = now - CauldronAt;
                // the vertical axis is squashed by perspective; undo it before measuring the turn
                float turn = travel > 0f ? Vector2.SignedAngle(new Vector2(a.x, a.y * 5.75f), new Vector2(b.x, b.y * 5.75f)) * Mathf.Deg2Rad / dt : 0f;
                swirlSpeed = Mathf.Lerp(swirlSpeed, Mathf.Clamp(turn, -9f, 9f), Smooth(travel > 0f ? 8f : 1.2f, dt));
            }
            swirlAngle += swirlSpeed * dt;
            liquid.color = Color.Lerp(liquid.color, liquidTarget, Smooth(3f, dt));
            var light = Color.Lerp(liquid.color, Color.white, 0.45f);
            light.a = Mathf.Clamp01(0.25f + Mathf.Abs(swirlSpeed) * 0.2f);
            for (int i = 0; i < swirl.Length; i++)
            {
                float angle = swirlAngle + i * Mathf.PI * 2f / swirl.Length, r = i % 2 == 0 ? 0.85f : 0.55f;
                swirl[i].transform.position = CauldronAt + new Vector2(Mathf.Cos(angle) * 1.3f, Mathf.Sin(angle) * 0.24f) * r;
                swirl[i].color = light;
            }

            bool stirring = Mathf.Abs(swirlSpeed) > 0.5f;
            var froth = Color.Lerp(liquid.color, Color.white, 0.2f);
            froth.a = 0.35f + 0.65f * Mathf.Clamp01(Mathf.Max(brew.Heat, Mathf.Abs(swirlSpeed) * 0.2f));
            foam.color = froth;
            if ((stirring || brew.Heat > 0.05f) && (foamWait -= dt) <= 0f) { foamWait = 0.35f; foam.flipX = !foam.flipX; }

            // quanto a cor se afastou da água diz se há algo no caldeirão
            float brewed = (Mathf.Abs(liquid.color.r - Water.r) + Mathf.Abs(liquid.color.g - Water.g) + Mathf.Abs(liquid.color.b - Water.b)) * 4f;
            var shine = Color.Lerp(liquid.color, Color.white, 0.1f);
            shine.a = Mathf.Lerp(0.05f, 0.45f, brewed) * (1f + 0.12f * Mathf.Sin(Time.time * 2.5f));
            glow.color = shine;

            rippleWait -= dt;
            if (speed > 0.7f && rippleWait <= 0f) { SpawnRipple(spoon.position); rippleWait = 0.14f; }
            for (int i = 0; i < ripples.Length; i++)
            {
                rippleAge[i] += dt * 1.2f;
                ripples[i].enabled = rippleAge[i] < 1f;
                ripples[i].transform.localScale = Vector3.one * (0.4f + rippleAge[i] * 0.8f);
                ripples[i].color = new Color(1f, 1f, 1f, Mathf.Clamp01(1f - rippleAge[i]) * 0.5f);
            }

            bubbleWait -= dt * (0.4f + brew.Heat * 4f + speed * 0.5f);
            if (bubbleWait <= 0f)
            {
                bubbleWait = 0.4f;
                var air = Color.Lerp(liquid.color, Color.white, 0.6f);
                air.a = 0.8f;
                Emit(CauldronAt + new Vector2(Random.Range(-1.1f, 1.1f), Random.Range(-0.12f, 0.12f)), new Vector2(0f, Random.Range(0.5f, 0.9f)), 0f, 1.1f, Random.Range(0.5f, 1.1f), air, 0f, Item, bubbleSprite);
            }
            Fade(sounds.Bubble, Mathf.Clamp01(speed / 6f) * 0.35f + brew.Heat * 0.1f, 6f);
        }

        void SpawnRipple(Vector2 at)
        {
            // kept inside the liquid: the largest ripple is 1.2 wide
            ripples[nextRipple].transform.position = ClampEllipse(at, CauldronAt, 0.8f, 0.12f);
            rippleAge[nextRipple] = 0f;
            nextRipple = (nextRipple + 1) % ripples.Length;
        }

        void MoveBellows()
        {
            float y = HandleTop - squeeze * Stroke;
            handle.position = new Vector2(BellowsX, y);
            folds.localScale = new Vector3(1f, (y - FoldsBottom) / FoldsHeight, 1f);
        }

        void UpdateBellows(float dt)
        {
            float before = squeeze;
            if (hold == Hold.Bellows)
            {
                squeezeTarget = Mathf.Clamp01(squeezeTarget + (lastMouse.y - mouse.y) / Stroke);
                squeeze = Mathf.Lerp(squeeze, squeezeTarget, Smooth(35f, dt));
            }
            else squeeze = Mathf.Lerp(squeeze, 0f, Smooth(7f, dt));
            MoveBellows();

            float delta = squeeze - before;
            brew.Cool(dt);
            sparkWait -= dt;
            if (hold == Hold.Bellows && delta > 0f)
            {
                if (sparkWait <= 0f && delta > 0.01f)
                {
                    sparkWait = 0.07f;
                    Burst(new Vector2(CauldronAt.x + Random.Range(-0.9f, 0.9f), FireY), Art.Rgb(0xffb43a), 3, 2.2f, 2f, 0.5f);
                }
                var result = brew.Pump(delta * 0.28f);
                if (result != null) Resolve(result);
            }
            float rate = dt > 0f ? Mathf.Abs(delta) / dt : 0f;
            Fade(sounds.Whoosh, Mathf.Clamp01(rate / 3f) * (delta > 0f ? 0.6f : 0.2f), 20f);

            float heat = brew.Heat;
            float flicker = Mathf.PerlinNoise(7.3f, Time.time * 4f);
            fire.color = new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f + heat * 0.5f + (flicker - 0.5f) * 0.25f));
            var ember = Art.Rgb(0xff8a2a);
            ember.a = (0.1f + 0.25f * heat) * (1f + (flicker - 0.5f) * 0.4f);
            fireGlow.color = ember;
            if (heat > 0f && (emberWait -= dt * heat * 2f) <= 0f)
            {
                emberWait = Random.Range(0.6f, 1.4f);
                Emit(new Vector2(CauldronAt.x + Random.Range(-0.9f, 0.9f), FireY), new Vector2(Random.Range(-0.2f, 0.2f), Random.Range(0.6f, 1.2f)), 0f, 0.9f, 0.3f, Art.Rgb(0xffb43a));
            }
            heatFill.transform.localScale = new Vector3(1f, heat, 1f);
            heatFill.transform.position = new Vector3(HeatAt.x, HeatAt.y - 1f + heat, 0f);
            heatFill.color = Color.Lerp(Art.Rgb(0xd9a32e), Art.Rgb(0xe8481c), heat);
        }

        void Resolve(BrewResult result)
        {
            if (result.Effect == null)
            {
                ShowNotice("Nada aqui: leve a poção até um círculo");
                sounds.Play(sounds.Puff, 0.5f);
                for (int i = 0; i < 14; i++)
                    Emit(CauldronAt + new Vector2(Random.Range(-0.9f, 0.9f), 0f), new Vector2(Random.Range(-0.4f, 0.4f), Random.Range(0.5f, 1.4f)),
                        0f, Random.Range(0.8f, 1.4f), 1.5f, new Color(0.62f, 0.56f, 0.5f, 0.35f), 1.5f);
                return;
            }
            if (potionTime >= 0f) Store();
            potionTime = 0f;
            flying = result;
            potion.color = PotionColor(result.Effect.Name);
            potion.transform.localScale = Vector3.zero;
            potion.enabled = potionCork.enabled = true;
            potionText.text = "Poção de " + result.Effect.Name;
            for (int s = 0; s < 3; s++) bannerStars[s].color = StarColor(s < result.Stars);
            potionBanner.SetActive(true);
            liquidTarget = Water;
            noticeTime = 0f;
            sounds.Play(sounds.Chime, 0.5f);
            Burst(CauldronAt, potion.color, 24, 4f, 7f, 0.8f);
            Time.timeScale = 0f;
            pauseUntil = Time.unscaledTime + 0.06f;
        }

        internal static Color StarColor(bool filled) => filled ? Art.Rgb(0xffd34a) : new Color(0.25f, 0.18f, 0.14f, 1f);

        internal static Color PotionColor(string effect) => Art.Rgb(effect == "Fogo" ? 0xf0602a : effect == "Cura" ? 0x5fc04e : 0xa57be0);

        void ShowNotice(string text)
        {
            notice.text = text;
            noticeTime = 2.5f;
        }

        void Store()
        {
            shop.Add(new Potion(flying.Effect.Name, flying.Stars));
            flying = null;
            potion.enabled = potionCork.enabled = false;
            potionTime = -1f;
            StockChanged();
        }

        internal void StockChanged()
        {
            for (int i = 0; i < Shop.Capacity; i++)
            {
                bool there = i < shop.Stock.Count;
                shelfPotions[i].enabled = shelfCorks[i].enabled = there;
                if (there) shelfPotions[i].color = PotionColor(shop.Stock[i].EffectName);
                for (int s = 0; s < 3; s++)
                {
                    shelfStars[i * 3 + s].enabled = there;
                    if (there) shelfStars[i * 3 + s].color = StarColor(s < shop.Stock[i].Stars);
                }
            }
            counter.Refresh();
        }

        void UpdateMap(float dt)
        {
            for (int i = 0; i < 3; i++)
            {
                if (brew.Effects[i].Discovered && !effectViews[i].activeSelf)
                {
                    effectViews[i].SetActive(true);
                    effectPop[i] = 0.001f;
                    unknownHint.SetActive(false);
                    discovery.text = "Descobriu: " + brew.Effects[i].Name;
                    discoveryTime = 2.5f;
                    sounds.Play(sounds.Discover, 0.5f);
                }
                if (effectPop[i] > 0f)
                {
                    effectPop[i] = Mathf.Min(1f, effectPop[i] + dt * 2.5f);
                    effectViews[i].transform.localScale = Vector3.one * Overshoot(effectPop[i]);
                }
            }
            marker.position = OnMap(brew.Position);

            int used = 0;
            var end = DrawPath(brew.Position, brew.Pending, new Color(0.29f, 0.18f, 0.11f, 0.9f), ref used);
            if (hold == Hold.Ingredient || hold == Hold.Contents)
            {
                int plant = hold == Hold.Ingredient ? ghostPlant : mortarPlant;
                preview.Clear();
                Plants[plant].AppendSteps(hold == Hold.Ingredient ? 0f : grinder.Grind, preview);
                var color = Art.Rgb(PlantHex[plant]);
                color.a = 0.55f;
                DrawPath(end, preview, color, ref used);
            }
            for (int i = used; i < dotsUsed; i++) pathDots[i].enabled = false;
            dotsUsed = used;
        }

        N DrawPath(N at, IReadOnlyList<N> steps, Color color, ref int used)
        {
            const float spacing = 0.26f; // map units
            float next = spacing;
            for (int i = 0; i < steps.Count; i++)
            {
                var to = Brew.Clamp(at + steps[i]);
                float length = N.Distance(at, to);
                for (; next <= length && used < pathDots.Length; next += spacing)
                {
                    var dot = pathDots[used++];
                    dot.enabled = true;
                    dot.color = color;
                    dot.transform.position = OnMap(N.Lerp(at, to, next / length));
                }
                next -= length;
                at = to;
            }
            return at;
        }

        static float Overshoot(float t)
        {
            float u = t - 1f;
            return 1f + 2.7f * u * u * u + 1.7f * u * u;
        }

        void Emit(Vector2 at, Vector2 velocity, float gravity, float life, float size, Color color, float grow = 0f, int order = Effects, Sprite sprite = null)
        {
            ref var p = ref particles[nextParticle];
            nextParticle = (nextParticle + 1) % particles.Length;
            p.Velocity = velocity;
            p.Gravity = gravity;
            p.Life = p.MaxLife = life;
            p.Size = size;
            p.Grow = grow;
            p.Alpha = color.a;
            p.View.transform.position = at;
            p.View.transform.localScale = Vector3.one * size;
            p.View.sprite = sprite != null ? sprite : dotSprite;
            p.View.color = color;
            p.View.sortingOrder = order;
            p.View.enabled = true;
        }

        void Burst(Vector2 at, Color color, int count, float speed, float gravity, float life)
        {
            for (int i = 0; i < count; i++)
                Emit(at, new Vector2(Random.Range(-0.6f, 0.6f), Random.Range(0.4f, 1f)) * speed, gravity, life * Random.Range(0.6f, 1f), Random.Range(0.4f, 0.8f), color);
        }

        void Splash(Color color, int count) => Burst(CauldronAt, color, count, 3.2f, 10f, 0.55f);

        void UpdateFeedback(float dt)
        {
            for (int i = 0; i < particles.Length; i++)
            {
                ref var p = ref particles[i];
                if (!p.View.enabled) continue;
                p.Life -= dt;
                if (p.Life <= 0f) { p.View.enabled = false; continue; }
                p.Velocity.y -= p.Gravity * dt;
                p.View.transform.position += (Vector3)(p.Velocity * dt);
                p.View.transform.localScale = Vector3.one * (p.Size + p.Grow * (p.MaxLife - p.Life));
                var color = p.View.color;
                color.a = p.Alpha * Mathf.Clamp01(p.Life / p.MaxLife * 2f);
                p.View.color = color;
            }

            noticeTime -= dt;
            discoveryTime -= dt;
            notice.gameObject.SetActive(noticeTime > 0f);
            discovery.gameObject.SetActive(discoveryTime > 0f);

            if (potionTime < 0f) { potionBanner.SetActive(false); return; }
            potionTime += dt;
            var shown = new Vector2(CauldronAt.x, 0.1f);
            if (potionTime < 1.2f)
            {
                potion.transform.position = shown;
                potion.transform.localScale = Vector3.one * PotionSize * Overshoot(Mathf.Clamp01(potionTime / 0.35f));
            }
            else
            {
                float t = Mathf.SmoothStep(0f, 1f, (potionTime - 1.2f) / 0.5f);
                potion.transform.position = Vector2.Lerp(shown, RowSlot(Mathf.Min(shop.Stock.Count, 7)), t);
                potion.transform.localScale = Vector3.one * Mathf.Lerp(PotionSize, ShelfFlask, t);
                if (potionTime >= 1.7f) Store();
            }
        }

        void UpdateHint()
        {
            string text;
            if (hold == Hold.Ingredient) text = "Solte no pilão ou direto no caldeirão";
            else if (hold == Hold.Contents) text = "Solte no caldeirão";
            else if (mortarPlant >= 0) text = grinder.Grind < 1f ? "Gire o socador dentro do pilão para moer" : "Leve o pó ao caldeirão";
            else if (brew.EffectHere(out int stars) != null)
                text = stars == 3 || brew.Pending.Count == 0 ? "Use o fole para fixar o efeito" : "Já dá uma poção: use o fole, ou mexa mais para chegar perto do centro";
            else if (brew.Pending.Count > 0) text = "Mexa o caldeirão para a poção andar no mapa";
            else text = "Arraste uma planta até o pilão";
            if (hint.text != text) hint.text = text;
        }
    }
}
