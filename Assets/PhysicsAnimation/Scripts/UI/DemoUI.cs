using UnityEngine;
using UnityEngine.UI;

namespace PhysicsAnimation
{
    /// <summary>
    /// 全部界面由代码生成：顶部全局控制、三个系统大按钮、可折叠子面板、说明区。
    /// 支持“开始 / 暂停 / 速度 / 移动 / 重力”全局操作，且与三个系统完全解耦。
    /// </summary>
    public sealed class DemoUI : MonoBehaviour
    {
        private MotionSystem _motion;
        private RopeSystem _rope;
        private ParticleSystemController _particles;
        private DemoSettings _settings;
        private SimulationClock _clock;

        private static readonly float[] SpeedSteps = { 0.1f, 0.25f, 0.5f, 1f, 1.5f, 2f };
        private int _speedIndex = 3;
        private int _currentSystem;
        private bool _syncing;
        private bool _helpExpanded = true;

        private Button _pauseButton;
        private Button _moveButton;
        private Text _stateLabel;
        private Text _springHint;
        private Text _selectedEmitterLabel;
        private Text _helpText;
        private Text _helpToggleLabel;
        private GameObject _helpBody;
        private Transform _emitterList;
        private Image _colorPreview;
        private GameObject _system1;
        private GameObject _system2;
        private GameObject _system3;
        private GameObject _groupA;
        private GameObject _groupB;
        private GameObject _groupC;
        private Button _headerA;
        private Button _headerB;
        private Button _headerC;

        private UIFactory.SliderRow _redRow;
        private UIFactory.SliderRow _greenRow;
        private UIFactory.SliderRow _blueRow;
        private UIFactory.SliderRow _sizeRow;
        private UIFactory.SliderRow _speedRow;
        private UIFactory.SliderRow _lifeRow;
        private UIFactory.SliderRow _gravityRow;
        private UIFactory.SliderRow _globalSpeedRow;
        private InputField _minutesInput;
        private InputField _secondsInput;
        private Toggle _gravityToggle;
        private Toggle _frictionToggle;
        private Toggle _bounceToggle;

        public void Bind(MotionSystem motion, RopeSystem rope, ParticleSystemController particles)
        {
            _motion = motion;
            _rope = rope;
            _particles = particles;
            _settings = DemoSettings.Instance;
            _clock = SimulationClock.Instance;
            Build();

            _particles.SelectionChanged += SyncEmitterUI;
            _particles.ListChanged += RebuildEmitterList;
            RebuildEmitterList();
            SyncEmitterUI();
        }

        private void Update()
        {
            if (_clock == null || _settings == null) return;

            string state = _clock.State == SimState.Running ? "运行中"
                : _clock.State == SimState.Paused ? "已暂停" : "未开始";
            _stateLabel.text = "状态：" + state + "　速度 ×" + _clock.Speed.ToString("F2");
            SetButtonText(_pauseButton, _clock.State == SimState.Paused ? "继续" : "暂停");

            _moveButton.GetComponent<Image>().color = _settings.MoveMode
                ? new Color(0.18f, 0.68f, 0.42f) : UIFactory.AccentColor;
            _springHint.text = _motion.SpringHint;

            if (_particles.Selected != null && _particles.Selected.Emitting)
            {
                ParticleEmitter emitter = _particles.Selected;
                _selectedEmitterLabel.text = "已选中发射器：" + emitter.Age.ToString("F1") + "s / "
                    + emitter.Config.Duration.ToString("F1") + "s（喷射中）";
            }
            else if (_particles.Selected != null)
            {
                _selectedEmitterLabel.text = "已选中发射器：喷射结束，等待粒子消散";
            }
            else
            {
                _selectedEmitterLabel.text = "未选中发射器（点击小黑方块或蓝环可选中）";
            }

            _globalSpeedRow.Value.text = _clock.Speed.ToString("F2");
        }

        private void Build()
        {
            GameObject canvasObject = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            BuildTopBar(canvasObject.transform);
            BuildLeftPanel(canvasObject.transform);
            BuildHelpPanel(canvasObject.transform);
            ShowSystem(0);
        }

        private void BuildTopBar(Transform parent)
        {
            GameObject bar = UIFactory.Panel("TopBar", parent, new Color(0.96f, 0.97f, 0.99f, 0.98f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -56f), Vector2.zero);

            Text title = UIFactory.Label("Title", bar.transform, "物理动画演示 · Unity 2022.3 · 正交 3D 视图", 18,
                UIFactory.HeaderColor);
            RectTransform titleRect = (RectTransform)title.transform;
            titleRect.anchorMin = new Vector2(0f, 0f);
            titleRect.anchorMax = new Vector2(0f, 1f);
            titleRect.offsetMin = new Vector2(340f, 0f);
            titleRect.offsetMax = new Vector2(700f, 0f);

            UIFactory.MakeButton("Start", bar.transform, "开始", () => _clock.StartSimulation(),
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(12f, 9f), new Vector2(96f, 47f));
            _pauseButton = UIFactory.MakeButton("Pause", bar.transform, "暂停", () => _clock.PauseOrResume(),
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(104f, 9f), new Vector2(188f, 47f));

            UIFactory.MakeButton("Speed", bar.transform, "速度", CycleSpeed,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(196f, 9f), new Vector2(280f, 47f));

            GameObject speedContainer = UIFactory.Node("SpeedContainer", bar.transform,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(288f, 8f), new Vector2(480f, 48f));
            _globalSpeedRow = UIFactory.MakeSlider("SpeedSlider", speedContainer.transform, "速度 0.1 - 2",
                0.1f, 2f, _clock.Speed, null);
            WireSlider(_globalSpeedRow, v => _clock.SetSpeed(v), "F2");

            _moveButton = UIFactory.MakeButton("Move", bar.transform, "移动 ⤢", () =>
                {
                    _settings.MoveMode = !_settings.MoveMode;
                },
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(488f, 9f), new Vector2(600f, 47f),
                UIFactory.AccentColor, 15);

            GameObject gravityContainer = UIFactory.Node("GravityContainer", bar.transform,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(610f, 8f), new Vector2(820f, 48f));
            _gravityRow = UIFactory.MakeSlider("GravitySlider", gravityContainer.transform, "重力系数（全局）",
                0f, 25f, _settings.Gravity, null);
            WireSlider(_gravityRow, v => _settings.Gravity = v, "F2");

            _stateLabel = UIFactory.Label("State", bar.transform, "", 15, UIFactory.HeaderColor, TextAnchor.MiddleRight);
            RectTransform stateRect = (RectTransform)_stateLabel.transform;
            stateRect.anchorMin = new Vector2(1f, 0f);
            stateRect.anchorMax = new Vector2(1f, 1f);
            stateRect.offsetMin = new Vector2(-520f, 0f);
            stateRect.offsetMax = new Vector2(-16f, 0f);
        }

        private void BuildLeftPanel(Transform parent)
        {
            GameObject left = UIFactory.Panel("LeftPanel", parent, UIFactory.PanelColor,
                new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(330f, -56f));

            AddSystemButton(left.transform, 0, "1  模拟物理运动效果", 10f);
            AddSystemButton(left.transform, 1, "2  柔体模拟系统", 58f);
            AddSystemButton(left.transform, 2, "3  粒子模拟系统", 106f);

            UIFactory.MakeScrollView("SystemScrollView", left.transform, Vector2.zero, Vector2.one,
                new Vector2(0f, 8f), new Vector2(0f, -156f), out RectTransform content);

            BuildSystem1(content);
            BuildSystem2(content);
            BuildSystem3(content);
        }

        private void AddSystemButton(Transform parent, int index, string text, float top)
        {
            UIFactory.MakeButton("System" + (index + 1), parent, text, () => ShowSystem(index),
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(10f, top - 42f), new Vector2(-10f, top),
                index == 0 ? UIFactory.HeaderColor : new Color(0.28f, 0.48f, 0.72f), 16);
        }

        private GameObject CreateSystemPanel(Transform content, string name)
        {
            GameObject panel = UIFactory.Node(name, content, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            VerticalLayoutGroup layout = panel.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 8f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            panel.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return panel;
        }

        private Text AddTitle(Transform parent, string text)
        {
            Text label = UIFactory.Label("Title", parent, text, 16, UIFactory.HeaderColor);
            label.gameObject.AddComponent<LayoutElement>().preferredHeight = 26f;
            return label;
        }

        private Text AddInfo(Transform parent, string text, int height)
        {
            Text label = UIFactory.Label("Info", parent, text, 13, new Color(0.32f, 0.36f, 0.42f));
            label.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
            return label;
        }

        private void BuildSystem1(Transform content)
        {
            _system1 = CreateSystemPanel(content, "System1Panel");
            AddInfo(_system1.transform,
                "三个子界面可同时展开；点击彩色标题栏可折叠/展开并切换到对应创建模式。黄色方块为刚体。", 42);

            UIFactory.MakeGroup("GroupA", _system1.transform, "[+] a. 抛物线效果", header =>
            {
                _motion.SetMode(MotionSystem.EditMode.Projectile);
                ToggleGroup(ref _groupA, ref _headerA, header, "a. 抛物线效果");
            }, out _groupA);
            _headerA = _groupA.transform.parent.Find("Header").GetComponent<Button>();

            UIFactory.SliderRow friction = UIFactory.MakeSlider("Friction", _groupA.transform,
                "地面摩擦系数（仅系统1）", 0f, 1f, _settings.GroundFriction, null);
            WireSlider(friction, v => _settings.GroundFriction = v, "F2");

            UIFactory.SliderRow sensitivity = UIFactory.MakeSlider("Sensitivity", _groupA.transform,
                "拖拽灵敏度（速度/单位）", 0.5f, 12f, _motion.VelocityPerUnit, null);
            WireSlider(sensitivity, v => _motion.VelocityPerUnit = v, "F2");

            UIFactory.SliderRow deadZone = UIFactory.MakeSlider("DeadZone", _groupA.transform,
                "点击判定阈值", 0.05f, 1f, _motion.DeadZone, null);
            WireSlider(deadZone, v => _motion.DeadZone = v, "F2");

            UIFactory.SliderRow maxSpeed = UIFactory.MakeSlider("MaxSpeed", _groupA.transform,
                "最大初速度", 2f, 40f, _motion.MaxSpeed, null);
            WireSlider(maxSpeed, v => _motion.MaxSpeed = v, "F1");
            AddInfo(_groupA.transform,
                "空白处按下确定生成点 → 向投掷方向的反方向拖拽（箭头为实际朝向）→ 松开。幅度小于阈值则原地自由落体。出界自动删除。", 62);

            UIFactory.MakeGroup("GroupB", _system1.transform, "[+] b. 匀速直线效果", header =>
            {
                _motion.SetMode(MotionSystem.EditMode.Linear);
                ToggleGroup(ref _groupB, ref _headerB, header, "b. 匀速直线效果");
            }, out _groupB);
            _headerB = _groupB.transform.parent.Find("Header").GetComponent<Button>();

            UIFactory.MakeToggle("BounceToggle", _groupB.transform, "新建方块带“反弹”标记",
                _motion.BounceForNewLinear, v => _motion.BounceForNewLinear = v);
            UIFactory.MakeButton("ToggleLastBounce", _groupB.transform, "切换最近方块的反弹状态",
                () => _motion.ToggleLastBounce(), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                UIFactory.SoftColor, 14).gameObject.AddComponent<LayoutElement>().preferredHeight = 32f;
            AddInfo(_groupB.transform,
                "无视重力，方向与鼠标拖拽一致。反弹方块碰地将上下速度对换；未标记方块贴地按摩擦系数减速。", 46);

            UIFactory.MakeGroup("GroupC", _system1.transform, "[+] c. 弹簧效果", header =>
            {
                _motion.SetMode(MotionSystem.EditMode.Spring);
                ToggleGroup(ref _groupC, ref _headerC, header, "c. 弹簧效果");
            }, out _groupC);
            _headerC = _groupC.transform.parent.Find("Header").GetComponent<Button>();

            UIFactory.SliderRow k = UIFactory.MakeSlider("SpringK", _groupC.transform,
                "弹簧系数 k", 1f, 200f, _motion.SpringConstant, null);
            WireSlider(k, v => _motion.SpringConstant = v, "F1");
            UIFactory.SliderRow rest = UIFactory.MakeSlider("SpringLength", _groupC.transform,
                "弹簧原长 L0", 0.5f, 8f, _motion.SpringRestLength, null);
            WireSlider(rest, v => _motion.SpringRestLength = v, "F2");
            UIFactory.SliderRow damping = UIFactory.MakeSlider("SpringDamping", _groupC.transform,
                "阻尼系数", 0f, 10f, _motion.SpringDamping, null);
            WireSlider(damping, v => _motion.SpringDamping = v, "F2");

            UIFactory.MakeButton("CreateSpring", _groupC.transform, "创建（防误触）", () => _motion.ArmSpring(),
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, UIFactory.HeaderColor, 15)
                .gameObject.AddComponent<LayoutElement>().preferredHeight = 34f;
            _springHint = AddInfo(_groupC.transform, "", 32);
            AddInfo(_groupC.transform,
                "创建后依次点击空白处放置黑固定点与黄色质量块；深蓝 MM 弹簧直径 1cm、无碰撞体积。黑点可拖动且 z 不变。", 54);

            UIFactory.MakeButton("ClearMotion", _system1.transform, "清空系统 1", () => _motion.ClearAll(),
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, UIFactory.SoftColor, 14)
                .gameObject.AddComponent<LayoutElement>().preferredHeight = 30f;

            _groupA.SetActive(true);
            _groupB.SetActive(false);
            _groupC.SetActive(false);
            SetHeaderText(_headerA, "[-] a. 抛物线效果");
            SetHeaderText(_headerB, "[+] b. 匀速直线效果");
            SetHeaderText(_headerC, "[+] c. 弹簧效果");
        }

        private void ToggleGroup(ref GameObject body, ref Button header, Button clicked, string title)
        {
            bool show = !body.activeSelf;
            body.SetActive(show);
            SetHeaderText(clicked, (show ? "[-] " : "[+] ") + title);
        }

        private void BuildSystem2(Transform content)
        {
            _system2 = CreateSystemPanel(content, "System2Panel");
            AddTitle(_system2.transform, "柔体模拟 · 绳索");
            AddInfo(_system2.transform,
                "点击“创建”后，在空白处松开生成黑固定点，其下方生成 3cm 绳索。开始后才自由落体。", 46);

            UIFactory.SliderRow length = UIFactory.MakeSlider("RopeLength", _system2.transform,
                "绳索长度", 1f, 10f, _rope.RopeLength, null);
            WireSlider(length, v => _rope.RopeLength = v, "F2");

            UIFactory.MakeButton("CreateRope", _system2.transform, "创建（防误触）", () => _rope.Arm(),
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, UIFactory.HeaderColor, 15)
                .gameObject.AddComponent<LayoutElement>().preferredHeight = 34f;
            UIFactory.MakeButton("ClearRope", _system2.transform, "清空绳索", () => _rope.Clear(),
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, UIFactory.SoftColor, 14)
                .gameObject.AddComponent<LayoutElement>().preferredHeight = 30f;
            AddInfo(_system2.transform,
                "拖动黑点可移动整条绳索；点击绳段或尾部节点可拉扯，超出累计绳长时自动做极限截断，避免撕裂。", 56);
        }

        private void BuildSystem3(Transform content)
        {
            _system3 = CreateSystemPanel(content, "System3Panel");
            AddTitle(_system3.transform, "粒子模拟 · 发射器");
            AddInfo(_system3.transform,
                "点击“创建”后在空白处按下并拖拽：发射方向 opposite 鼠标（箭头为实际朝向）。点击黑方块拖位置，点击蓝环改朝向。", 56);

            UIFactory.SliderRow red = UIFactory.MakeSlider("Red", _system3.transform, "颜色 R", 0f, 1f,
                _particles.Template.Color.r, null);
            UIFactory.SliderRow green = UIFactory.MakeSlider("Green", _system3.transform, "颜色 G", 0f, 1f,
                _particles.Template.Color.g, null);
            UIFactory.SliderRow blue = UIFactory.MakeSlider("Blue", _system3.transform, "颜色 B", 0f, 1f,
                _particles.Template.Color.b, null);
            _redRow = red; _greenRow = green; _blueRow = blue;

            GameObject preview = UIFactory.Panel("ColorPreview", _system3.transform, _particles.Template.Color,
                Vector2.zero, Vector2.one, new Vector2(8f, 0f), new Vector2(-8f, 0f));
            preview.AddComponent<LayoutElement>().preferredHeight = 18f;
            _colorPreview = preview.GetComponent<Image>();

            WireSlider(red, v => SetColorChannel(0, v), "F2");
            WireSlider(green, v => SetColorChannel(1, v), "F2");
            WireSlider(blue, v => SetColorChannel(2, v), "F2");

            _sizeRow = UIFactory.MakeSlider("ParticleSize", _system3.transform, "粒子大小", 0.02f, 0.5f,
                _particles.Template.Size, null);
            WireSlider(_sizeRow, v => ApplyParticleConfig(c => c.Size = v), "F3");
            _speedRow = UIFactory.MakeSlider("ParticleSpeed", _system3.transform, "发射速度", 0f, 20f,
                _particles.Template.Speed, null);
            WireSlider(_speedRow, v => ApplyParticleConfig(c => c.Speed = v), "F2");
            _lifeRow = UIFactory.MakeSlider("ParticleLife", _system3.transform, "粒子存在时间 (s)", 0.2f, 10f,
                _particles.Template.Life, null);
            WireSlider(_lifeRow, v => ApplyParticleConfig(c => c.Life = v), "F2");

            _minutesInput = UIFactory.MakeInput("EmitMinutes", _system3.transform, "发射时长（分）", "0",
                value => ParseEmitTime(value, true));
            _secondsInput = UIFactory.MakeInput("EmitSeconds", _system3.transform, "发射时长（秒）", "10",
                value => ParseEmitTime(value, false));

            _gravityToggle = UIFactory.MakeToggle("ParticleGravity", _system3.transform, "受重力",
                _particles.Template.UseGravity, v => ApplyParticleConfig(c => c.UseGravity = v));
            _frictionToggle = UIFactory.MakeToggle("ParticleFriction", _system3.transform, "受地面摩擦",
                _particles.Template.UseFriction, v => ApplyParticleConfig(c => c.UseFriction = v));
            _bounceToggle = UIFactory.MakeToggle("ParticleBounce", _system3.transform, "碰地反弹",
                _particles.Template.Bounce, v => ApplyParticleConfig(c => c.Bounce = v));

            UIFactory.MakeButton("CreateEmitter", _system3.transform, "创建（防误触）", () => _particles.Arm(),
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, UIFactory.HeaderColor, 15)
                .gameObject.AddComponent<LayoutElement>().preferredHeight = 34f;
            UIFactory.MakeButton("ClearEmitters", _system3.transform, "清空发射器", () => _particles.ClearAll(),
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, UIFactory.SoftColor, 14)
                .gameObject.AddComponent<LayoutElement>().preferredHeight = 30f;

            AddTitle(_system3.transform, "发射器列表（点击选中后可实时改参数）");
            GameObject listObject = UIFactory.Node("EmitterList", _system3.transform, Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero);
            VerticalLayoutGroup listLayout = listObject.AddComponent<VerticalLayoutGroup>();
            listLayout.spacing = 3f;
            listLayout.childControlWidth = true;
            listLayout.childControlHeight = true;
            listLayout.childForceExpandWidth = true;
            listLayout.childForceExpandHeight = false;
            listObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _emitterList = listObject.transform;

            _selectedEmitterLabel = AddInfo(_system3.transform, "未选中发射器", 30);
        }

        private void BuildHelpPanel(Transform parent)
        {
            GameObject panel = UIFactory.Panel("HelpPanel", parent, UIFactory.PanelColor,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-430f, 12f), new Vector2(-12f, 232f));
            UIFactory.MakeButton("HelpToggle", panel.transform, "简易说明（点击隐藏/展开）", ToggleHelp,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(8f, -40f), new Vector2(-8f, -8f),
                UIFactory.HeaderColor, 14);
            _helpBody = UIFactory.Node("HelpBody", panel.transform, Vector2.zero, Vector2.one,
                new Vector2(8f, 8f), new Vector2(-8f, -44f));
            _helpText = UIFactory.Label("HelpText", _helpBody.transform, "", 13);
            _helpToggleLabel = _helpBody.transform.parent.Find("HelpToggle/Text").GetComponent<Text>();
        }

        private void ToggleHelp()
        {
            _helpExpanded = !_helpExpanded;
            _helpBody.SetActive(_helpExpanded);
            if (_helpToggleLabel != null)
                _helpToggleLabel.text = _helpExpanded ? "简易说明（点击隐藏）" : "简易说明（点击展开）";
        }

        private void ShowSystem(int index)
        {
            _currentSystem = index;
            _system1.SetActive(index == 0);
            _system2.SetActive(index == 1);
            _system3.SetActive(index == 2);
            if (index != 0) _motion.SetMode(MotionSystem.EditMode.None);
            if (index != 1) _rope.Disarm();
            if (index != 2) _particles.Disarm();

            switch (index)
            {
                case 0:
                    _helpText.text = "【系统1】先展开子界面并点击标题启用创建模式；空白处按下+拖拽确定初速度（抛物线为反向）。未点击“开始”时只保存初速度，方块静止。拖拽任意黄块可改位置与速度。";
                    break;
                case 1:
                    _helpText.text = "【系统2】调整绳长 →“创建”→ 空白处点击生成黑点与绳索。开始后自由落体；拖动黑点或绳上节点均可实时改变形态，超长自动截断。";
                    break;
                default:
                    _helpText.text = "【系统3】先在左侧设置颜色/大小/速度/寿命/发射时长与三个开关 →“创建”→ 空白处拖拽设定朝向。黑方块拖位置，蓝环拖朝向；每个发射器参数独立保存。";
                    break;
            }
        }

        private void CycleSpeed()
        {
            _speedIndex = (_speedIndex + 1) % SpeedSteps.Length;
            _clock.SetSpeed(SpeedSteps[_speedIndex]);
            _globalSpeedRow.Slider.value = SpeedSteps[_speedIndex];
        }

        private void WireSlider(UIFactory.SliderRow row, System.Action<float> apply, string format)
        {
            row.Value.text = row.Slider.value.ToString(format);
            row.Slider.onValueChanged.AddListener(v =>
            {
                row.Value.text = v.ToString(format);
                if (!_syncing) apply(v);
            });
        }

        private void SetColorChannel(int channel, float value)
        {
            ApplyParticleConfig(config =>
            {
                Color color = config.Color;
                if (channel == 0) color.r = value;
                else if (channel == 1) color.g = value;
                else color.b = value;
                config.Color = color;
            });
            Color preview = _colorPreview.color;
            if (channel == 0) preview.r = value;
            else if (channel == 1) preview.g = value;
            else preview.b = value;
            _colorPreview.color = preview;
        }

        private void ApplyParticleConfig(System.Action<EmitterConfig> apply)
        {
            if (_syncing) return;
            apply(_particles.Template);
            if (_particles.Selected != null) apply(_particles.Selected.Config);
        }

        private void ParseEmitTime(string value, bool isMinutes)
        {
            if (_syncing || !float.TryParse(value, out float parsed)) return;
            if (parsed < 0f) parsed = 0f;
            ApplyParticleConfig(config =>
            {
                if (isMinutes) config.EmitMinutes = parsed;
                else config.EmitSeconds = parsed;
            });
        }

        private void SyncEmitterUI()
        {
            _syncing = true;
            EmitterConfig config = _particles.Selected != null ? _particles.Selected.Config : _particles.Template;
            _redRow.Slider.value = config.Color.r;
            _greenRow.Slider.value = config.Color.g;
            _blueRow.Slider.value = config.Color.b;
            _sizeRow.Slider.value = config.Size;
            _speedRow.Slider.value = config.Speed;
            _lifeRow.Slider.value = config.Life;
            _minutesInput.text = config.EmitMinutes.ToString("F0");
            _secondsInput.text = config.EmitSeconds.ToString("F0");
            _gravityToggle.isOn = config.UseGravity;
            _frictionToggle.isOn = config.UseFriction;
            _bounceToggle.isOn = config.Bounce;
            _colorPreview.color = config.Color;
            _syncing = false;
        }

        private void RebuildEmitterList()
        {
            if (_emitterList == null) return;
            for (int i = _emitterList.childCount - 1; i >= 0; i--)
                Destroy(_emitterList.GetChild(i).gameObject);

            for (int i = 0; i < _particles.Emitters.Count; i++)
            {
                ParticleEmitter emitter = _particles.Emitters[i];
                if (emitter == null) continue;
                int index = i + 1;
                ParticleEmitter target = emitter;
                Button button = UIFactory.MakeButton("Emitter" + index, _emitterList,
                    "发射器 " + index + (target == _particles.Selected ? "  ←选中" : ""),
                    () => _particles.Select(target), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    target == _particles.Selected ? UIFactory.HeaderColor : UIFactory.SoftColor, 13);
                button.gameObject.AddComponent<LayoutElement>().preferredHeight = 28f;
            }
        }

        private static void SetButtonText(Button button, string text)
        {
            Text label = button.GetComponentInChildren<Text>();
            if (label != null) label.text = text;
        }

        private static void SetHeaderText(Button button, string text) => SetButtonText(button, text);
    }
}
