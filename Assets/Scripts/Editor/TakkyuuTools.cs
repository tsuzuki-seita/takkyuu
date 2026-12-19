using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Takkyuu.EditorTools
{
    public static class TakkyuuTools
    {
        private const string ScenePath = "Assets/Scenes/Takkyuu.unity";
        private const string OutputPath = "docs";

        private static readonly Color Accent = new Color32(255, 122, 47, 255);
        private static readonly Color Secondary = new Color32(52, 82, 122, 255);
        private static readonly Color Sheet = new Color32(10, 17, 29, 245);
        private static readonly Color Track = new Color32(0, 0, 0, 90);
        private static readonly Color Dark = new Color32(24, 16, 8, 255);

        private static Font font;
        private static Sprite rounded;

        [MenuItem("Takkyuu/1. プロジェクト設定を適用")]
        public static void ApplySettings()
        {
            PlayerSettings.WebGL.template = "PROJECT:Takkyuu";
            // GitHub Pages は Content-Encoding ヘッダーを設定できないため、Unity 側では圧縮しない
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            PlayerSettings.WebGL.nameFilesAsHashes = true;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.defaultWebScreenWidth = 1080;
            PlayerSettings.defaultWebScreenHeight = 1920;
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("Takkyuu: プロジェクト設定を適用しました");
        }

        [MenuItem("Takkyuu/2. シーンを作り直す")]
        public static void RebuildSceneFromMenu()
        {
            if (File.Exists(ScenePath) && !EditorUtility.DisplayDialog("シーンを作り直す",
                    ScenePath + " を初期状態で上書きします。手作業の変更は失われます。", "作り直す", "キャンセル")) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildScene();
        }

        [MenuItem("Takkyuu/3. WebGLビルド（docsフォルダへ出力）")]
        public static void BuildWebGL()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL))
            {
                Debug.LogError("Takkyuu: WebGL Build Support がありません。Unity Hub の Installs > Add modules から追加してください");
                return;
            }
            ApplySettings();
            FileUtil.DeleteFileOrDirectory(OutputPath + "/Build");
            BuildReport report = BuildPipeline.BuildPlayer(new[] { ScenePath }, OutputPath, BuildTarget.WebGL, BuildOptions.None);
            if (report.summary.result != BuildResult.Succeeded)
            {
                Debug.LogError("Takkyuu: ビルドに失敗しました");
                return;
            }
            File.WriteAllText(OutputPath + "/.nojekyll", string.Empty);
            Debug.Log("Takkyuu: docs フォルダへ出力しました");
        }

        public static void BuildScene()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            rounded = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
            var camera = cameraObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(15, 27, 45, 255);
            camera.orthographic = true;
            camera.cullingMask = 0;

            var motion = new GameObject("MotionBridge").AddComponent<MotionBridge>();
            var network = new GameObject("NetworkBridge").AddComponent<NetworkBridge>();
            var sound = new GameObject("SoundPlayer", typeof(AudioSource)).AddComponent<SoundPlayer>();
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            GameUI ui = BuildCanvas();
            var controller = new GameObject("GameController").AddComponent<GameController>();
            Assign(controller, ("ui", ui), ("motion", motion), ("network", network), ("sound", sound));

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("Takkyuu: シーンを作成しました " + ScenePath);
        }

        private static GameUI BuildCanvas()
        {
            var canvasObject = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var ui = canvasObject.AddComponent<GameUI>();
            Transform root = canvasObject.transform;

            var background = NewRect("Background", root).gameObject.AddComponent<Image>();
            background.color = new Color32(15, 27, 45, 255);
            background.raycastTarget = false;
            Stretch(background.rectTransform);

            BuildLobbyPanel(ui, root);
            BuildGamePanel(ui, root);
            BuildResultPanel(ui, root);
            BuildDebugPanel(ui, root);
            Assign(ui, ("background", background));
            return ui;
        }

        private static void BuildLobbyPanel(GameUI ui, Transform root)
        {
            RectTransform lobby = Panel("LobbyPanel", root);
            Label("Title", lobby, "スマホ卓球", 130, 0f, 620f, 1000f, 180f, true);
            Label("Subtitle", lobby, "音を聞いて、振って、打ち返せ", 46, 0f, 490f, 1000f, 80f);
            Text status = Label("StatusText", lobby, "", 40, 0f, -640f, 960f, 160f);

            RectTransform gate = Panel("GateGroup", lobby);
            Button gateButton = MakeButton("GateButton", gate, "センサーと音を有効にする", 60, 0f, 40f, 900f, 300f, Accent, Dark, out _);
            Text gateMessage = Label("GateMessage", gate, "最初にここをタップ", 42, 0f, -210f, 900f, 180f);
            Button skip = MakeButton("SkipSensorButton", gate, "センサーなしで進む", 44, 0f, -390f, 700f, 130f, Secondary, Color.white, out _);
            skip.gameObject.SetActive(false);

            RectTransform menu = Panel("MenuGroup", lobby);
            Button host = MakeButton("HostButton", menu, "部屋を作る（ホスト）", 58, 0f, 270f, 900f, 190f, Accent, Dark, out _);
            Label("JoinCaption", menu, "または、相手の部屋に参加", 40, 0f, 90f, 900f, 70f);
            InputField input = MakeInput(menu, 0f, -30f, 900f, 150f);
            Button join = MakeButton("JoinButton", menu, "部屋に参加（ゲスト）", 58, 0f, -210f, 900f, 170f, Secondary, Color.white, out _);
            Button local = MakeButton("LocalButton", menu, "ひとりで練習（擬似接続）", 44, 0f, -440f, 900f, 130f, Secondary, Color.white, out _);

            RectTransform hosting = Panel("HostGroup", lobby);
            Label("RoomIdCaption", hosting, "ルームID", 48, 0f, 300f, 900f, 80f);
            Text roomId = Label("RoomIdText", hosting, "0000", 260, 0f, 120f, 1000f, 300f, true);
            Button copy = MakeButton("CopyUrlButton", hosting, "招待URLをコピー", 56, 0f, -150f, 900f, 170f, Accent, Dark, out Text copyLabel);
            Button cancel = MakeButton("CancelButton", hosting, "やめる", 44, 0f, -400f, 500f, 130f, Secondary, Color.white, out _);

            menu.gameObject.SetActive(false);
            hosting.gameObject.SetActive(false);
            Assign(ui, ("lobbyPanel", lobby.gameObject), ("gateGroup", gate.gameObject), ("gateButton", gateButton),
                ("gateMessage", gateMessage), ("skipSensorButton", skip), ("menuGroup", menu.gameObject), ("hostButton", host),
                ("roomInput", input), ("joinButton", join), ("localButton", local), ("hostGroup", hosting.gameObject),
                ("roomIdText", roomId), ("copyUrlButton", copy), ("copyUrlLabel", copyLabel), ("cancelButton", cancel),
                ("lobbyStatusText", status));
        }

        private static void BuildGamePanel(GameUI ui, Transform root)
        {
            RectTransform game = Panel("GamePanel", root);
            Label("MyCaption", game, "自分", 48, -270f, 730f, 400f, 70f);
            Label("OpponentCaption", game, "相手", 48, 270f, 730f, 400f, 70f);
            Text mine = Label("MyScoreText", game, "0", 300, -270f, 530f, 420f, 330f, true);
            Label("ScoreSeparator", game, "-", 160, 0f, 540f, 120f, 200f);
            Text theirs = Label("OpponentScoreText", game, "0", 300, 270f, 530f, 420f, 330f, true);
            Text rally = Label("RallyText", game, "", 46, 0f, 320f, 800f, 70f);
            Text turn = Label("TurnText", game, "", 128, 0f, 170f, 1020f, 190f, true);
            Text hint = Label("TurnHintText", game, "", 48, 0f, 40f, 1000f, 80f);

            RectTransform timer = Bar("TimerGauge", game, 0f, -50f, 900f, 44f, Color.white, out RectTransform timerFill);
            RectTransform accel = Bar("AccelGauge", game, 0f, -190f, 900f, 70f, new Color32(96, 200, 255, 255), out RectTransform accelFill);
            var marker = NewRect("ThresholdMarker", accel).gameObject.AddComponent<Image>();
            marker.raycastTarget = false;
            marker.rectTransform.anchorMin = new Vector2(0.6f, 0f);
            marker.rectTransform.anchorMax = new Vector2(0.6f, 1f);
            marker.rectTransform.sizeDelta = new Vector2(8f, 24f);
            Text swing = Label("SwingStateText", game, "待機", 46, 0f, -275f, 960f, 80f);
            Button leave = MakeButton("LeaveButton", game, "退出", 36, -370f, 870f, 280f, 100f, Track, Color.white, out Text leaveLabel);
            game.gameObject.SetActive(false);

            Assign(ui, ("gamePanel", game.gameObject), ("myScoreText", mine), ("opponentScoreText", theirs), ("turnText", turn),
                ("turnHintText", hint), ("rallyText", rally), ("timerGauge", timer.gameObject), ("timerFill", timerFill),
                ("accelFill", accelFill), ("accelFillImage", accelFill.GetComponent<Image>()), ("swingStateText", swing),
                ("leaveButton", leave), ("leaveLabel", leaveLabel));
        }

        private static void BuildResultPanel(GameUI ui, Transform root)
        {
            RectTransform result = Panel("ResultPanel", root);
            Text title = Label("ResultText", result, "", 190, 0f, 520f, 1000f, 260f, true);
            Text score = Label("FinalScoreText", result, "", 230, 0f, 230f, 1000f, 280f, true);
            Text rally = Label("MaxRallyText", result, "", 60, 0f, 30f, 1000f, 100f);
            Button rematch = MakeButton("RematchButton", result, "もう1戦する", 64, 0f, -160f, 900f, 190f, Accent, Dark, out _);
            Button leave = MakeButton("ResultLeaveButton", result, "ロビーに戻る", 44, 0f, -370f, 600f, 130f, Track, Color.white, out _);
            result.gameObject.SetActive(false);
            Assign(ui, ("resultPanel", result.gameObject), ("resultText", title), ("finalScoreText", score),
                ("maxRallyText", rally), ("rematchButton", rematch), ("resultLeaveButton", leave));
        }

        private static void BuildDebugPanel(GameUI ui, Transform root)
        {
            RectTransform panel = Panel("DebugPanel", root);
            Button toggle = MakeButton("DebugToggleButton", panel, "調整", 36, 400f, 870f, 220f, 100f, Track, Color.white, out _);

            RectTransform body = NewRect("DebugBody", panel);
            body.anchorMin = new Vector2(0f, 0f);
            body.anchorMax = new Vector2(1f, 0f);
            body.pivot = new Vector2(0.5f, 0f);
            body.sizeDelta = new Vector2(0f, 640f);
            body.gameObject.AddComponent<Image>().color = Sheet;

            Label("WindowCaption", body, "返球の制限時間", 36, -330f, 270f, 360f, 60f, false, TextAnchor.MiddleLeft);
            Slider window = MakeSlider("WindowSlider", body, 70f, 270f, 400f, 0.5f, 4f, 1.5f);
            Text windowValue = Label("WindowValueText", body, "", 36, 410f, 270f, 220f, 60f);
            Label("ThresholdCaption", body, "振りの強さ", 36, -330f, 180f, 360f, 60f, false, TextAnchor.MiddleLeft);
            Slider threshold = MakeSlider("ThresholdSlider", body, 70f, 180f, 400f, 4f, 35f, 12f);
            Text thresholdValue = Label("ThresholdValueText", body, "", 36, 410f, 180f, 220f, 60f);
            Text note = Label("SettingsNoteText", body, "", 30, 0f, 115f, 1000f, 50f);
            Button test = MakeButton("TestSwingButton", body, "テスト用スイング（長押しで連続動作）", 40, 0f, 25f, 1000f, 120f, Accent, Dark, out _);
            var hold = test.gameObject.AddComponent<HoldButton>();
            Text log = Label("LogText", body, "", 26, 0f, -175f, 1000f, 260f, false, TextAnchor.UpperLeft);
            body.gameObject.SetActive(false);

            Assign(ui, ("debugToggleButton", toggle), ("debugBody", body.gameObject), ("windowSlider", window),
                ("windowValueText", windowValue), ("thresholdSlider", threshold), ("thresholdValueText", thresholdValue),
                ("settingsNoteText", note), ("testSwingButton", hold), ("logText", log));
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        private static RectTransform Panel(string name, Transform parent)
        {
            RectTransform rect = NewRect(name, parent);
            Stretch(rect);
            return rect;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static Text Label(string name, Transform parent, string content, int size, float x, float y, float width, float height,
            bool bold = false, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var text = NewRect(name, parent).gameObject.AddComponent<BrowserText>();
            Place(text.rectTransform, x, y, width, height);
            StyleText(text, content, size, Color.white, anchor, bold);
            return text;
        }

        private static void StyleText(Text text, string content, int size, Color color, TextAnchor anchor, bool bold)
        {
            text.font = font;
            text.text = content;
            text.fontSize = size;
            text.color = color;
            text.alignment = anchor;
            text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
        }

        private static Image Box(GameObject target, Color color)
        {
            var image = target.AddComponent<Image>();
            image.sprite = rounded;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 0.3f;
            image.color = color;
            return image;
        }

        private static Button MakeButton(string name, Transform parent, string content, int size, float x, float y, float width, float height,
            Color color, Color textColor, out Text label)
        {
            RectTransform rect = NewRect(name, parent);
            Place(rect, x, y, width, height);
            Image image = Box(rect.gameObject, color);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            label = Label("Label", rect, content, size, 0f, 0f, width, height, true);
            label.color = textColor;
            Stretch(label.rectTransform);
            return button;
        }

        private static InputField MakeInput(Transform parent, float x, float y, float width, float height)
        {
            RectTransform rect = NewRect("RoomInput", parent);
            Place(rect, x, y, width, height);
            Image image = Box(rect.gameObject, Color.white);
            var input = rect.gameObject.AddComponent<InputField>();

            Text placeholder = Label("Placeholder", rect, "4桁のルームID", 54, 0f, 0f, width, height);
            placeholder.color = new Color32(95, 105, 120, 255);
            Stretch(placeholder.rectTransform);

            var value = NewRect("Text", rect).gameObject.AddComponent<Text>();
            StyleText(value, "", 84, new Color32(15, 27, 45, 255), TextAnchor.MiddleCenter, true);
            value.supportRichText = false;
            Stretch(value.rectTransform);

            input.targetGraphic = image;
            input.textComponent = value;
            input.placeholder = placeholder;
            input.contentType = InputField.ContentType.Custom;
            input.characterValidation = InputField.CharacterValidation.Integer;
            input.keyboardType = TouchScreenKeyboardType.NumberPad;
            input.characterLimit = 4;
            input.navigation = new Navigation { mode = Navigation.Mode.None };
            return input;
        }

        private static RectTransform Bar(string name, Transform parent, float x, float y, float width, float height, Color color, out RectTransform fill)
        {
            RectTransform track = NewRect(name, parent);
            Place(track, x, y, width, height);
            var trackImage = track.gameObject.AddComponent<Image>();
            trackImage.color = Track;
            trackImage.raycastTarget = false;
            fill = NewRect("Fill", track);
            var fillImage = fill.gameObject.AddComponent<Image>();
            fillImage.color = color;
            fillImage.raycastTarget = false;
            Stretch(fill);
            return track;
        }

        private static Slider MakeSlider(string name, Transform parent, float x, float y, float width, float min, float max, float value)
        {
            RectTransform rect = NewRect(name, parent);
            Place(rect, x, y, width, 70f);
            var hitArea = rect.gameObject.AddComponent<Image>();
            hitArea.color = Color.clear;

            RectTransform track = NewRect("Background", rect);
            track.anchorMin = new Vector2(0f, 0.4f);
            track.anchorMax = new Vector2(1f, 0.6f);
            track.offsetMin = track.offsetMax = Vector2.zero;
            track.gameObject.AddComponent<Image>().color = Secondary;

            RectTransform fillArea = NewRect("Fill Area", rect);
            fillArea.anchorMin = new Vector2(0f, 0.4f);
            fillArea.anchorMax = new Vector2(1f, 0.6f);
            fillArea.offsetMin = fillArea.offsetMax = Vector2.zero;
            RectTransform fill = NewRect("Fill", fillArea);
            fill.sizeDelta = Vector2.zero;
            fill.gameObject.AddComponent<Image>().color = Accent;

            RectTransform handleArea = Panel("Handle Slide Area", rect);
            RectTransform handle = NewRect("Handle", handleArea);
            handle.sizeDelta = new Vector2(56f, 0f);
            Image handleImage = Box(handle.gameObject, Color.white);

            var slider = rect.gameObject.AddComponent<Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handleImage;
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = value;
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            return slider;
        }

        private static void Assign(UnityEngine.Object target, params (string field, UnityEngine.Object value)[] references)
        {
            var serialized = new SerializedObject(target);
            foreach ((string field, UnityEngine.Object value) in references)
            {
                SerializedProperty property = serialized.FindProperty(field);
                if (property == null) throw new InvalidOperationException($"{target.GetType().Name}.{field} が見つかりません");
                property.objectReferenceValue = value;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
