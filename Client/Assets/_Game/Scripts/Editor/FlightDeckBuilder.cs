#if UNITY_EDITOR
using System.IO;
using Leidian.Battle;
using Leidian.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Leidian.Editor
{
    internal static class FlightDeckBuilder
    {
        private static readonly Color Glass = new Color(0.045f, 0.085f, 0.125f, 0.80f);
        private static readonly Color ElectricCyan = new Color(0.18f, 0.84f, 1f, 0.94f);
        private static readonly Color Amber = new Color(1f, 0.78f, 0.30f, 0.94f);
        private static readonly Color Gold = new Color(1f, 0.88f, 0.34f, 0.94f);
        private static readonly Color Crimson = new Color(1f, 0.30f, 0.16f, 0.95f);
        private static Font _font;
        private static Sprite _ringSprite;
        private static Sprite _discSprite;

        // Procedurally bake crisp anti-aliased circular UI sprites (zero external asset needed!)
        private static Sprite BakeCircleSprite(string name, bool ringOnly)
        {
            string dir = M1SceneBuilder.Art + "Rail/";
            Directory.CreateDirectory(dir);
            string path = dir + name + ".png";
            int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a;
                    if (ringOnly)
                    {
                        float outer = Mathf.Clamp01((0.97f - r) * 24f);
                        float inner = Mathf.Clamp01((r - 0.82f) * 24f);
                        float fill = Mathf.Clamp01((0.84f - r) * 16f) * 0.24f;
                        a = Mathf.Clamp01(outer * inner + fill);
                    }
                    else
                    {
                        a = Mathf.Clamp01((0.96f - r) * 24f);
                    }
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        public static void Create(Camera camera, BattleController battle, FighterController fighter)
        {
            _font = AssetDatabase.LoadAssetAtPath<Font>(M1SceneBuilder.Art + "Type/FlightSans.ttf");
            _ringSprite = BakeCircleSprite("UiRing", true);
            _discSprite = BakeCircleSprite("UiDisc", false);

            var canvas = new GameObject("Flight controls", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1;
            canvas.sortingOrder = 100;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1440, 810);
            scaler.matchWidthOrHeight = 0.60f;
            new GameObject("Flight Input", typeof(EventSystem), typeof(StandaloneInputModule));

            var deck = canvas.gameObject.AddComponent<FlightDeck>();
            deck.battle = battle;
            deck.safeArea = Stretch("Safe area", canvas.transform);

            // Briefing / Pause / Settlement Overlay
            var brief = Stretch("Mission", deck.safeArea);
            deck.briefing = brief.gameObject;
            var shade = Stretch("Text contrast", brief);
            shade.anchorMax = new Vector2(1, 0);
            shade.sizeDelta = new Vector2(0, 148);
            shade.pivot = new Vector2(0.5f, 0);
            var gradient = shade.gameObject.AddComponent<HudShade>();
            gradient.color = new Color(0.03f, 0.055f, 0.08f, 0.78f);
            gradient.raycastTarget = false;
            deck.heading = Label("Mission name", brief, "云海要塞", 38, Vector2.zero, 28, 52, 340, 54);
            deck.instruction = Label("Controls", brief, "WASD/摇杆驾驶  /  E或点4怪放连锁雷电  /  X按住导弹齐射  /  空格桶滚  /  Q终极过载", 15, Vector2.zero, 30, 22, 760, 24);
            deck.launch = ButtonAt(brief, "进入战斗", new Vector2(1, 0), -28, 28, 152, 50, Amber, true);
            deck.launchLabel = deck.launch.GetComponentInChildren<Text>();

            // Combat Instruments HUD
            var hud = Stretch("Flight instruments", deck.safeArea);
            deck.instruments = hud.gameObject;

            // Full-screen smart touch layer (Left = Visual Joystick, Right/Enemies = Chain Lightning Tap!)
            var drag = Stretch("Flight stick", hud);
            drag.gameObject.AddComponent<Image>().color = Color.clear;
            var stick = drag.gameObject.AddComponent<FlightStick>();
            stick.fighter = fighter;
            stick.mission = battle.rail;

            // Visible Sci-Fi Virtual Joystick (Bottom-Left ergonomic thumb pad with crisp contrast backing!)
            var joyBase = Box("VirtualJoystick", hud, Vector2.zero, 118, 114, 152, 152);
            joyBase.pivot = new Vector2(0.5f, 0.5f);
            var joyBackdrop = joyBase.gameObject.AddComponent<Image>();
            joyBackdrop.sprite = _discSprite;
            joyBackdrop.color = new Color(0.03f, 0.08f, 0.14f, 0.48f);
            joyBackdrop.raycastTarget = false;

            var joyRing = Stretch("JoystickRing", joyBase).gameObject.AddComponent<Image>();
            joyRing.sprite = _ringSprite;
            joyRing.color = new Color(0.36f, 0.94f, 1f, 0.85f);
            joyRing.raycastTarget = false;

            var joyKnob = Box("JoystickKnob", joyBase, new Vector2(0.5f, 0.5f), 0, 0, 58, 58);
            var joyKnobImg = joyKnob.gameObject.AddComponent<Image>();
            joyKnobImg.sprite = _discSprite;
            joyKnobImg.color = new Color(0.42f, 0.96f, 1f, 0.92f);
            joyKnobImg.raycastTarget = false;
            stick.stickBase = joyBase;
            stick.stickKnob = joyKnob;
            stick.visualRadius = 48f;

            // Compact Throttle Pill (Boost / Cruise / Brake) beside the Virtual Joystick
            var throttleBtn = ButtonAt(hud, "巡航", Vector2.zero, 214, 34, 86, 38, Glass, false);
            deck.throttleButton = throttleBtn;
            deck.throttleReadout = throttleBtn.GetComponentInChildren<Text>();

            // Vector Sight Overlay
            if (battle.rail)
            {
                var sight = Stretch("Acquisition display", hud).gameObject.AddComponent<RailSight>();
                sight.mission = battle.rail;
                sight.raycastTarget = false;

                // Numbered Lightning Target Order Badges (⚡1, ⚡2, ⚡3, ⚡4)
                var badgeRoot = Stretch("LightningBadges", hud);
                deck.lightningBadges = new Text[4];
                for (int i = 0; i < 4; i++)
                {
                    var bRect = Box("LightningBadge_" + i, badgeRoot, new Vector2(0.5f, 0.5f), 0, 0, 72, 32);
                    var bText = bRect.gameObject.AddComponent<Text>();
                    Style(bText, "⚡" + (i + 1), 22);
                    bText.alignment = TextAnchor.MiddleCenter;
                    bText.fontStyle = FontStyle.Bold;
                    bText.color = new Color(0.42f, 0.96f, 1f, 1f);
                    var outline = bRect.gameObject.AddComponent<Outline>();
                    outline.effectColor = new Color(0.08f, 0.04f, 0.20f, 0.95f);
                    outline.effectDistance = new Vector2(1.6f, -1.6f);
                    bRect.gameObject.SetActive(false);
                    deck.lightningBadges[i] = bText;
                }
            }

            var meters = hud.gameObject.AddComponent<BattleHudView>();
            M1SceneBuilder.SetObject(meters, "battle", battle);
            M1SceneBuilder.SetObject(meters, "fighter", fighter);

            // Top-Left Telemetry Box (Compact & Clean)
            var topLeft = new Vector2(0, 1);
            var panel = Box("Telemetry", hud, topLeft, 18, -18, 212, 88);
            panel.gameObject.AddComponent<Image>().color = Glass;
            var accentLeft = Box("AccentLeft", panel, topLeft, 0, 0, 4, 88);
            accentLeft.gameObject.AddComponent<Image>().color = ElectricCyan;
            deck.wave = Label("Wave", panel, "", 16, topLeft, 14, -8, 186, 22);
            Meter(panel, meters, "hpBar", "机体", 36, new Color(0.52f, 0.96f, 0.86f));
            Meter(panel, meters, "ultimateBar", "过载", 60, Amber);

            // Top-Center Boss Bar
            var topCenter = new Vector2(0.5f, 1f);
            var bossPanel = Box("BossTelemetry", hud, topCenter, 0, -18, 460, 46);
            bossPanel.gameObject.AddComponent<Image>().color = Glass;
            deck.bossRoot = bossPanel.gameObject;
            deck.bossLabel = Label("BossLabel", bossPanel, "云海要塞", 15, topCenter, 0, -6, 440, 20);
            deck.bossLabel.alignment = TextAnchor.MiddleCenter;
            deck.bossLabel.color = Amber;
            var bBarRect = Box("BossBar", bossPanel, topCenter, 0, -30, 424, 8);
            bBarRect.gameObject.AddComponent<Image>().color = new Color(1, 1, 1, 0.16f);
            var bFill = Stretch("Fill", bBarRect);
            bFill.gameObject.AddComponent<Image>().color = Crimson;
            deck.bossBar = bBarRect.gameObject.AddComponent<Slider>();
            deck.bossBar.fillRect = bFill;
            deck.bossBar.interactable = false;
            deck.bossBar.transition = Selectable.Transition.None;
            bossPanel.gameObject.SetActive(false);

            // Upper-Center Clean Tactical Banner
            var banner = Box("TacticalBanner", hud, topCenter, 0, -76, 520, 60);
            banner.gameObject.AddComponent<Image>().color = new Color(0.03f, 0.06f, 0.10f, 0.76f);
            var bannerLine = Box("BannerAccent", banner, topCenter, 0, 0, 520, 3);
            bannerLine.gameObject.AddComponent<Image>().color = ElectricCyan;
            deck.bannerRoot = banner.gameObject;
            deck.bannerTitle = Label("BannerTitle", banner, "", 21, topCenter, 0, -7, 500, 26);
            deck.bannerTitle.alignment = TextAnchor.MiddleCenter;
            deck.bannerTitle.color = Gold;
            deck.bannerSub = Label("BannerSub", banner, "", 14, topCenter, 0, -34, 500, 20);
            deck.bannerSub.alignment = TextAnchor.MiddleCenter;
            deck.bannerSub.color = new Color(0.84f, 0.95f, 1f, 0.92f);
            banner.gameObject.SetActive(false);

            // Top-Right Pause + Crisp Combo Panel
            deck.pause = ButtonAt(hud, "暂停", Vector2.one, -18, -18, 84, 42, Glass, false);

            var topRight = Vector2.one;
            var comboPanel = Box("ComboPanel", hud, topRight, -18, -72, 196, 72);
            comboPanel.gameObject.AddComponent<Image>().color = Glass;
            deck.comboRoot = comboPanel.gameObject;
            deck.comboRank = Label("ComboRank", comboPanel, "S", 32, new Vector2(0, 1), 12, -9, 96, 40);
            deck.comboRank.horizontalOverflow = HorizontalWrapMode.Overflow;
            deck.comboRank.alignment = TextAnchor.MiddleLeft;
            deck.comboRank.color = Amber;
            deck.comboCount = Label("ComboCount", comboPanel, "0 HIT", 18, topRight, -12, -17, 86, 26);
            deck.comboCount.horizontalOverflow = HorizontalWrapMode.Overflow;
            deck.comboCount.alignment = TextAnchor.MiddleRight;
            var cBarRect = Box("ComboBar", comboPanel, new Vector2(0.5f, 0f), 0, 10, 172, 4);
            cBarRect.gameObject.AddComponent<Image>().color = new Color(1, 1, 1, 0.16f);
            var cFill = Stretch("Fill", cBarRect);
            cFill.gameObject.AddComponent<Image>().color = ElectricCyan;
            deck.comboBar = cBarRect.gameObject.AddComponent<Slider>();
            deck.comboBar.fillRect = cFill;
            deck.comboBar.interactable = false;
            deck.comboBar.transition = Selectable.Transition.None;
            comboPanel.gameObject.SetActive(false);

            // === RIGHT-HAND 4-SKILL ERGONOMIC ARC (Circular Sci-Fi Skill Pads!) ===
            var corner = new Vector2(1, 0);

            // Skill 1 (Hero Main Pad): Chain Lightning [E]
            var lightningBtn = SkillPad(hud, "连锁雷电", "连锁雷电\n[E]", corner, -96, 94, 118, ElectricCyan, true, out var lCdMask);
            deck.lightningButton = lightningBtn;
            deck.lightningReadout = lightningBtn.GetComponentInChildren<Text>();
            deck.lightningCdMask = lCdMask;

            // Skill 2: Missile Volley [X] (Hold to Scan -> Release to Launch!)
            var lockBtn = SkillPad(hud, "导弹齐射", "导弹齐射\n[X]", corner, -214, 72, 96, Amber, true, out _);
            if (battle.rail) lockBtn.gameObject.AddComponent<RailLockPad>().mission = battle.rail;
            deck.lockReadout = lockBtn.GetComponentInChildren<Text>();

            // Skill 3: Barrel Roll Deflect [Space] (Keep object name "桶滚" so existing tests find it!)
            var dodgeBtn = SkillPad(hud, "桶滚", "桶滚 x2\n[空格]", corner, -186, 178, 86, Glass, false, out _);
            M1SceneBuilder.SetObject(meters, "dodgeButton", dodgeBtn);
            deck.dodgeReadout = dodgeBtn.GetComponentInChildren<Text>();

            // Skill 4: Overdrive Ultimate [Q]
            var ultBtn = SkillPad(hud, "终极", "终极 50%", corner, -76, 212, 92, new Color(0.14f, 0.22f, 0.34f, 0.88f), false, out _);
            M1SceneBuilder.SetObject(meters, "ultimateButton", ultBtn);
            deck.ultButtonLabel = ultBtn.GetComponentInChildren<Text>();

            hud.gameObject.SetActive(false);
        }

        private static Button SkillPad(Transform parent, string name, string label, Vector2 anchor, float x, float y, float diameter, Color tint, bool darkText, out Image cdMask)
        {
            var rect = Box(name, parent, anchor, x, y, diameter, diameter);
            rect.pivot = new Vector2(0.5f, 0.5f);

            var bg = rect.gameObject.AddComponent<Image>();
            bg.sprite = _discSprite;
            bg.color = tint;

            var ring = Stretch("BorderRing", rect).gameObject.AddComponent<Image>();
            ring.sprite = _ringSprite;
            ring.color = darkText ? new Color(1f, 1f, 1f, 0.85f) : new Color(0.42f, 0.94f, 1f, 0.72f);
            ring.raycastTarget = false;

            // Cooldown radial fill overlay
            cdMask = Stretch("CdMask", rect).gameObject.AddComponent<Image>();
            cdMask.sprite = _discSprite;
            cdMask.color = new Color(0.02f, 0.05f, 0.09f, 0.76f);
            cdMask.type = Image.Type.Filled;
            cdMask.fillMethod = Image.FillMethod.Radial360;
            cdMask.fillOrigin = (int)Image.Origin360.Top;
            cdMask.fillClockwise = false;
            cdMask.fillAmount = 0f;
            cdMask.enabled = false;
            cdMask.raycastTarget = false;

            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            var nav = button.navigation; nav.mode = Navigation.Mode.None; button.navigation = nav;

            var text = Stretch("Label", rect).gameObject.AddComponent<Text>();
            Style(text, label, diameter >= 110 ? 17 : 15);
            text.alignment = TextAnchor.MiddleCenter;
            text.fontStyle = FontStyle.Bold;
            text.color = darkText ? new Color(0.05f, 0.08f, 0.12f) : Color.white;
            return button;
        }

        private static RectTransform Stretch(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static RectTransform Box(string name, Transform parent, Vector2 anchor,
            float x, float y, float w, float h)
        {
            var rect = Stretch(name, parent);
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.sizeDelta = new Vector2(w, h);
            rect.anchoredPosition = new Vector2(x, y);
            return rect;
        }

        private static Text Label(string name, Transform parent, string content, int size, Vector2 anchor,
            float x, float y, float w, float h)
        {
            var text = Box(name, parent, anchor, x, y, w, h).gameObject.AddComponent<Text>();
            Style(text, content, size);
            return text;
        }

        private static void Style(Text text, string content, int size)
        {
            text.font = _font;
            text.fontSize = size;
            text.text = content;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.alignment = TextAnchor.MiddleLeft;
            text.color = Color.white;
            text.raycastTarget = false;
        }

        private static Button ButtonAt(Transform parent, string label, Vector2 anchor, float x, float y, float width, float height, Color tint, bool darkText)
        {
            var rect = Box(label, parent, anchor, x, y, width, height);
            var face = rect.gameObject.AddComponent<Image>();
            face.color = tint;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            var nav = button.navigation; nav.mode = Navigation.Mode.None; button.navigation = nav;
            var text = Stretch("Label", rect).gameObject.AddComponent<Text>();
            Style(text, label, darkText ? 19 : 16);
            text.alignment = TextAnchor.MiddleCenter;
            text.color = darkText ? new Color(0.08f, 0.10f, 0.12f) : Color.white;
            return button;
        }

        private static void Meter(Transform parent, BattleHudView hud, string field, string label, float y, Color color)
        {
            var anchor = new Vector2(0, 1);
            Label(label, parent, label, 14, anchor, 14, -y, 44, 18);
            var rect = Box(field, parent, anchor, 62, -y - 6, 126, 5);
            rect.gameObject.AddComponent<Image>().color = new Color(1, 1, 1, 0.18f);
            var fill = Stretch("Fill", rect);
            fill.gameObject.AddComponent<Image>().color = color;
            var slider = rect.gameObject.AddComponent<Slider>();
            slider.fillRect = fill;
            slider.interactable = false;
            slider.transition = Selectable.Transition.None;
            M1SceneBuilder.SetObject(hud, field, slider);
        }
    }
}
#endif
