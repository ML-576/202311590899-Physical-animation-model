using System;
using System.Collections.Generic;
using UnityEngine;

namespace PhysicsAnimation
{
    /// <summary>
    /// 紧凑 IMGUI。所有面板使用绝对坐标绘制，高度由内容实测得出：
    /// GUILayout 在固定高度区域里会压缩行高，这是之前文字被遮住的根因。
    ///
    /// 面板划分：
    ///   运行（开始/暂停/速度/重力/摩擦）｜系统（1/2/3 + 状态）｜操作（右上角）
    ///   当前系统操作行 → 参数面板 → 独立的说明面板
    /// 不依赖 Canvas / EventSystem / 预制体，挂到空物体即可运行。
    /// </summary>
    public sealed class DemoUI : MonoBehaviour
    {
        public static DemoUI Instance { get; private set; }

        private const float BtnH = 20f;
        private const float RowH = 26f;
        private const float GapY = 4f;
        private const float Margin = 4f;
        private const float Gap = 4f;
        private const float PanelW = 386f;
        private const float InnerPad = 9f;
        private const float LineH = 18f;
        private const float FieldH = 20f;
        private const string ParticleHint = "设置新建发射器参数：只有生成时勾选的受力才生效，之后改这里只影响后续新建的发射器；已生成的发射器仍可拖动黑方块改位置、拖动红点改方向。";

        private static readonly List<Rect> Blocks = new List<Rect>();

        private MotionSystem _motion;
        private RopeSystem _rope;
        private ParticleSystemController _particles;
        private DemoSettings _settings;
        private SimulationClock _clock;

        private int _currentSystem;
        private int _subTab;
        private bool _createOn;
        private bool _paramOpen = true;
        private string _minutes = "0";
        private string _seconds = "10";
        private string _helpText = "";

        private GUIStyle _btn;
        private GUIStyle _btnOn;
        private GUIStyle _tip;
        private GUIStyle _inline;
        private GUIStyle _field;
        private GUIStyle _toggle;
        private GUIStyle _bubble;
        private GUIStyle _slider;
        private GUIStyle _thumb;
        private Texture2D _bubbleTex;
        private Texture2D _onTex;
        private Texture2D _trackTex;
        private Texture2D _thumbTex;
        private bool _stylesReady;

        private void Awake()
        {
            Instance = this;
            Blocks.Clear();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Bind(MotionSystem motion, RopeSystem rope, ParticleSystemController particles)
        {
            _motion = motion;
            _rope = rope;
            _particles = particles;
            _settings = DemoSettings.Instance;
            _clock = SimulationClock.Instance;
            ShowSystem(0);
        }

        public static bool IsPointerOverUI(Vector2 screenPosition)
        {
            if (Instance == null) return false;
            Vector2 p = new Vector2(screenPosition.x, Screen.height - screenPosition.y);
            for (int i = 0; i < Blocks.Count; i++)
                if (Blocks[i].Contains(p)) return true;
            return false;
        }

        // ==================== 样式 ====================
        private void EnsureStyles()
        {
            if (_stylesReady) return;
            _stylesReady = true;

            _bubbleTex = Rounded(new Color(0.96f, 0.97f, 1f, 0.78f));
            _onTex = Solid(new Color(0.62f, 0.82f, 1f, 0.95f));
            _trackTex = Solid(new Color(0.70f, 0.74f, 0.80f, 0.85f));
            _thumbTex = Solid(new Color(0.20f, 0.50f, 0.90f, 1f));

            Font font = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei", "SimHei", "PingFang SC", "Arial" }, 12);
            if (font == null) font = GUI.skin.font;

            _btn = new GUIStyle(GUI.skin.button)
            {
                font = font,
                fontSize = 12,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(3, 3, 0, 0),
                fixedHeight = BtnH
            };
            _btnOn = new GUIStyle(_btn)
            {
                normal = new GUIStyleState { background = _onTex, textColor = new Color(0.06f, 0.18f, 0.34f) },
                hover = new GUIStyleState { background = _onTex, textColor = new Color(0.06f, 0.18f, 0.34f) },
                active = new GUIStyleState { background = _onTex, textColor = new Color(0.06f, 0.18f, 0.34f) }
            };
            _tip = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 12,
                alignment = TextAnchor.UpperLeft,
                wordWrap = true,
                clipping = TextClipping.Clip
            };
            _tip.normal.textColor = new Color(0.12f, 0.14f, 0.18f);
            _inline = new GUIStyle(_tip) { wordWrap = false, alignment = TextAnchor.MiddleLeft };
            _field = new GUIStyle(GUI.skin.textField)
            {
                font = font,
                fontSize = 12,
                alignment = TextAnchor.MiddleRight,
                fixedHeight = BtnH
            };
            _toggle = new GUIStyle(GUI.skin.toggle)
            {
                font = font,
                fontSize = 12,
                alignment = TextAnchor.MiddleLeft
            };
            _toggle.normal.textColor = new Color(0.12f, 0.14f, 0.18f);
            _bubble = new GUIStyle(GUI.skin.box)
            {
                normal = new GUIStyleState { background = _bubbleTex },
                border = new RectOffset(8, 8, 8, 8),
                padding = new RectOffset(8, 8, 6, 6)
            };
            _slider = new GUIStyle(GUI.skin.horizontalSlider)
            {
                normal = new GUIStyleState { background = _trackTex },
                hover = new GUIStyleState { background = _trackTex },
                active = new GUIStyleState { background = _trackTex },
                focused = new GUIStyleState { background = _trackTex },
                fixedHeight = 12f
            };
            _thumb = new GUIStyle(GUI.skin.horizontalSliderThumb)
            {
                normal = new GUIStyleState { background = _thumbTex },
                hover = new GUIStyleState { background = _thumbTex },
                active = new GUIStyleState { background = _thumbTex },
                focused = new GUIStyleState { background = _thumbTex },
                fixedWidth = 12f,
                fixedHeight = 14f
            };
        }

        private static Texture2D Solid(Color color)
        {
            var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            texture.SetPixel(0, 0, color);
            texture.Apply();
            texture.hideFlags = HideFlags.HideAndDontSave;
            return texture;
        }

        private static Texture2D Rounded(Color color)
        {
            const int size = 24;
            const float radius = 7f;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float cx = x + 0.5f;
                    float cy = y + 0.5f;
                    float dx = Mathf.Max(radius - cx, cx - (size - radius), 0f);
                    float dy = Mathf.Max(radius - cy, cy - (size - radius), 0f);
                    texture.SetPixel(x, y, dx * dx + dy * dy <= radius * radius ? color : Color.clear);
                }
            }
            texture.Apply();
            texture.hideFlags = HideFlags.HideAndDontSave;
            return texture;
        }

        // ==================== 绘制主流程 ====================
        private void OnGUI()
        {
            if (_clock == null || _settings == null || _motion == null ||
                _rope == null || _particles == null) return;
            EnsureStyles();
            Blocks.Clear();

            DrawRunPanel();
            DrawSystemPanel();
            DrawActionPanel();
            DrawOperationPanel();

            float top = Margin + RowH * 3f + GapY * 3f;
            if (_paramOpen)
            {
                float innerW = PanelW - InnerPad * 2f;
                float contentH = MeasureParams(innerW);
                float h = contentH + InnerPad * 2f;
                h = Mathf.Min(h, Mathf.Max(40f, Screen.height - top - Margin));

                Rect area = new Rect(Margin, top, PanelW, h);
                Blocks.Add(area);
                GUI.Box(area, GUIContent.none, _bubble);
                DrawParamsContent(new Rect(area.x + InnerPad, area.y + InnerPad, innerW, contentH));

                float helpTop = area.yMax + GapY;
                float helpH = TextHeight(_helpText, innerW) + InnerPad * 2f;
                helpH = Mathf.Min(helpH, Mathf.Max(30f, Screen.height - helpTop - Margin));
                if (helpH > 30f)
                {
                    Rect helpArea = new Rect(Margin, helpTop, PanelW, helpH);
                    Blocks.Add(helpArea);
                    GUI.Box(helpArea, GUIContent.none, _bubble);
                    GUI.Label(new Rect(helpArea.x + InnerPad, helpArea.y + InnerPad,
                        innerW, helpH - InnerPad * 2f), "说明：" + _helpText, _tip);
                }
            }
        }

        private static Rect Slot(float x, float y, float w) => new Rect(x, y, w, BtnH);

        private bool Btn(Rect rect, string text, bool active = false) =>
            GUI.Button(rect, text, active ? _btnOn : _btn);

        private void Panel(float y, float width)
        {
            Rect row = new Rect(Margin, y, width, RowH);
            Blocks.Add(row);
            GUI.Box(row, GUIContent.none, _bubble);
        }

        /// <summary>运行面板：开始 / 暂停 / 速度 / 重力 / 摩擦。三个面板彼此独立。</summary>
        private void DrawRunPanel()
        {
            float[] widths = { 42f, 42f, 32f, 56f, 32f, 32f, 56f, 32f, 32f, 56f, 32f };
            float total = Margin * 2f + Gap * (widths.Length - 1);
            for (int i = 0; i < widths.Length; i++) total += widths[i];
            Panel(0f, total);

            float x = Margin;
            float y = (RowH - BtnH) * 0.5f;
            if (Btn(Slot(x, y, widths[0]), "开始", _clock.State == SimState.Running))
                _clock.StartSimulation(); x += widths[0] + Gap;
            if (Btn(Slot(x, y, widths[1]), "暂停", _clock.State == SimState.Paused))
                _clock.Pause(); x += widths[1] + Gap;

            GUI.Label(Slot(x, y, widths[2]), "速度", _inline); x += widths[2] + Gap;
            float speed = GUI.HorizontalSlider(new Rect(x, y + 4f, widths[3], 12f),
                Safe(_clock.Speed, 0.1f, 2f), 0.1f, 2f, _slider, _thumb);
            if (!Mathf.Approximately(speed, _clock.Speed)) _clock.SetSpeed(speed); x += widths[3] + Gap;
            GUI.Label(Slot(x, y, widths[4]), _clock.Speed.ToString("F2"), _inline); x += widths[4] + Gap;

            GUI.Label(Slot(x, y, widths[5]), "重力", _inline); x += widths[5] + Gap;
            float gravity = GUI.HorizontalSlider(new Rect(x, y + 4f, widths[6], 12f),
                Safe(_settings.Gravity, 0f, 25f), 0f, 25f, _slider, _thumb);
            if (!Mathf.Approximately(gravity, _settings.Gravity)) _settings.Gravity = gravity; x += widths[6] + Gap;
            GUI.Label(Slot(x, y, widths[7]), _settings.Gravity.ToString("F1"), _inline); x += widths[7] + Gap;

            GUI.Label(Slot(x, y, widths[8]), "摩擦", _inline); x += widths[8] + Gap;
            float friction = GUI.HorizontalSlider(new Rect(x, y + 4f, widths[9], 12f),
                Safe(_settings.GroundFriction, 0f, 1f), 0f, 1f, _slider, _thumb);
            if (!Mathf.Approximately(friction, _settings.GroundFriction)) _settings.GroundFriction = friction; x += widths[9] + Gap;
            GUI.Label(Slot(x, y, widths[10]), _settings.GroundFriction.ToString("F2"), _inline);
        }

        /// <summary>系统面板：三个大按钮 + 当前状态。</summary>
        private void DrawSystemPanel()
        {
            float y = RowH + GapY;
            Panel(y, 452f);
            float by = y + (RowH - BtnH) * 0.5f;
            float x = Margin;
            string[] names = { "1 物理运动", "2 柔体绳索", "3 粒子系统" };
            for (int i = 0; i < names.Length; i++)
            {
                if (Btn(Slot(x, by, 90f), names[i], _currentSystem == i)) ShowSystem(i);
                x += 90f + Gap;
            }
            string state = _clock.State == SimState.Running ? "运行中"
                : _clock.State == SimState.Paused ? "已暂停" : "未开始";
            GUI.Label(Slot(x + 4f, by, 150f), "状态：" + state, _inline);
        }

        /// <summary>当前系统的操作按钮行。</summary>
        private void DrawActionPanel()
        {
            float y = (RowH + GapY) * 2f;
            float by = y + (RowH - BtnH) * 0.5f;
            float x = Margin;

            if (_currentSystem == 0)
            {
                Panel(y, 306f);
                if (Btn(Slot(x, by, 62f), "a 抛物线", _subTab == 0)) SelectSub(0); x += 62f + Gap;
                if (Btn(Slot(x, by, 56f), "b 匀速", _subTab == 1)) SelectSub(1); x += 56f + Gap;
                if (Btn(Slot(x, by, 56f), "c 弹簧", _subTab == 2)) SelectSub(2); x += 56f + Gap;
                if (Btn(Slot(x, by, 46f), "反弹", CurrentNewBounce))
                    CurrentNewBounce = !CurrentNewBounce; x += 46f + Gap;
                if (Btn(Slot(x, by, 46f), "参数", _paramOpen)) _paramOpen = !_paramOpen;
            }
            else
            {
                Panel(y, 60f);
                if (Btn(Slot(x, by, 52f), "参数", _paramOpen)) _paramOpen = !_paramOpen;
            }
        }

        /// <summary>右上角独立面板：创建 / 移动 / 删除 / 清除。</summary>
        private void DrawOperationPanel()
        {
            const float toolWidth = 44f;
            const float labelWidth = 30f;
            float width = labelWidth + toolWidth * 4f + Gap * 4f + Margin * 2f;
            float x0 = Screen.width - width - Margin;
            float y = 0f;
            Rect row = new Rect(x0, y, width, RowH);
            Blocks.Add(row);
            GUI.Box(row, GUIContent.none, _bubble);

            float x = x0 + Margin;
            float by = (RowH - BtnH) * 0.5f;
            GUI.Label(Slot(x, by, labelWidth), "操作", _inline); x += labelWidth + Gap;
            if (Btn(Slot(x, by, toolWidth), "创建", CurrentArmed)) ToggleCreate(); x += toolWidth + Gap;
            if (Btn(Slot(x, by, toolWidth), "移动", _settings.MoveMode))
                SetGlobalTool(move: !_settings.MoveMode); x += toolWidth + Gap;
            if (Btn(Slot(x, by, toolWidth), "删除", _settings.DeleteMode))
                SetGlobalTool(delete: !_settings.DeleteMode); x += toolWidth + Gap;
            if (Btn(Slot(x, by, toolWidth), "清除")) ClearEverything();
        }

        private bool CurrentArmed => _createOn;

        /// <summary>顶部“反弹”按钮跟随当前 a/b 子模式：a 控制抛物线，b 控制匀速。</summary>
        private bool CurrentNewBounce
        {
            get => _subTab == 0 ? _motion.BounceForNewProjectile : _motion.BounceForNewLinear;
            set
            {
                if (_subTab == 0) _motion.BounceForNewProjectile = value;
                else _motion.BounceForNewLinear = value;
            }
        }

        private void ApplyArm()
        {
            if (_motion == null || _rope == null || _particles == null) return;
            _motion.Disarm();
            _rope.Disarm();
            _particles.Disarm();
            if (!_createOn) return;

            if (_currentSystem == 0)
            {
                _motion.SetModeKeepArmed(SubMode());
                if (!_motion.Armed) _motion.Arm();
            }
            else if (_currentSystem == 1)
            {
                if (!_rope.Armed) _rope.Arm();
            }
            else if (!_particles.Armed)
            {
                _particles.Arm();
            }
        }

        private static MotionSystem.EditMode SubMode(int subTab) =>
            subTab == 0 ? MotionSystem.EditMode.Projectile
            : subTab == 1 ? MotionSystem.EditMode.Linear
            : MotionSystem.EditMode.Spring;

        private MotionSystem.EditMode SubMode() => SubMode(_subTab);

        private void ToggleCreate()
        {
            DemoSettings settings = _settings != null ? _settings : DemoSettings.Instance;
            if (settings != null)
            {
                settings.MoveMode = false;
                settings.DeleteMode = false;
            }
            _createOn = !_createOn;
            ApplyArm();
        }

        private void ClearEverything()
        {
            bool keepCreate = _createOn;
            _motion.ClearAll();
            _rope.Clear();
            _particles.ClearAll();
            _createOn = keepCreate;
            ApplyArm();
        }

        private void SetGlobalTool(bool move = false, bool delete = false)
        {
            if (move)
            {
                _settings.MoveMode = !_settings.MoveMode;
                if (_settings.MoveMode) _settings.DeleteMode = false;
            }
            if (delete)
            {
                _settings.DeleteMode = !_settings.DeleteMode;
                if (_settings.DeleteMode) _settings.MoveMode = false;
            }
            if (_settings.MoveMode || _settings.DeleteMode)
            {
                _createOn = false;
                ApplyArm();
            }
        }

        private void SelectSub(int index)
        {
            _subTab = index;
            if (_createOn && _currentSystem == 0) ApplyArm();
            else _motion.SetModeKeepArmed(SubMode(index));
            _paramOpen = true;
        }

        private void ShowSystem(int index)
        {
            _currentSystem = index;
            ApplyArm();

            switch (index)
            {
                case 0:
                    _helpText = "a/b/c 直接切换参数面板；右上角“创建”长亮后可连续放置，再点一次取消。抛物线方块默认碰地反弹，可用“反弹”按钮关闭；黄色方块之间弹性碰撞。“开始/暂停”控制运动；“删除”点选单个模型，“清除”一键清空全部。";
                    break;
                case 1:
                    _helpText = "调绳长 → 右上角“创建”→ 空白处点放黑点。每个球是独立质点，相邻球用固定绳段长度相连（像小朋友手拉手），拖动某个球会逐级带动上下邻居，牵一发而动全身。蓝色连线只显示球间极限距离、不产生力；绳段只约束距离不用弹簧力，所以不抽搐。球之间没有碰撞，只对黄色方块碰撞。开始后在重力与惯性下自然摇摆。";
                    break;
                default:
                    _helpText = "设置颜色/大小/速度/寿命与三个受力开关 → 右上角“创建”→ 空白处拖拽设定朝向。每个发射器生成时固定自己的受力，之后改面板只影响后续新建的发射器，先前的喷射不变。红点显示方向；“删除”点选单个发射器，“清除”一键清空全部。";
                    break;
            }
        }

        private void ApplyEmitTime(EmitterConfig target)
        {
            float minutes = float.TryParse(_minutes, out float m) && m >= 0f ? m : 0f;
            float seconds = float.TryParse(_seconds, out float s) && s >= 0f ? s : 10f;
            if (!Mathf.Approximately(target.EmitMinutes, minutes)) target.EmitMinutes = minutes;
            if (!Mathf.Approximately(target.EmitSeconds, seconds)) target.EmitSeconds = seconds;
        }

        // ==================== 参数面板：实测高度 + 绝对坐标 ====================
        private float TextHeight(string text, float width)
        {
            if (string.IsNullOrEmpty(text)) return LineH;
            return Mathf.Max(LineH, _tip.CalcHeight(new GUIContent(text), width));
        }

        private float MeasureParams(float w)
        {
            float h = 0f;
            if (_currentSystem == 0)
            {
                h += LineH; // 标题
                if (_subTab == 0)
                {
                    h += FieldH * 4f;
                    h += TextHeight("操作：点“创建”后，在空白处按下并拖拽，方向与速度同鼠标；轻点则自由落体。默认触地反弹，顶部“反弹”按钮可开关。", w);
                }
                else if (_subTab == 1)
                {
                    h += FieldH * 2f;
                    h += TextHeight("操作：点“创建”后按下并拖拽，方块沿鼠标方向匀速飞出；反弹块碰地交换上下速度。", w);
                }
                else
                {
                    h += FieldH * 3f;
                    h += TextHeight(_motion.SpringHint, w);
                }
            }
            else if (_currentSystem == 1)
            {
                h += LineH + FieldH;
                h += TextHeight("节点：1.0→4 个，每 +0.25 增加 1 个，不足则均分。", w);
                h += TextHeight("操作：点“创建”后放置黑点；开始后手拉手式自然摇摆，蓝线只显示球间极限距离；拖动某个球会逐级带动上下邻居。", w);
            }
            else
            {
                h += LineH + FieldH * 6f + FieldH + FieldH * 3f;
                h += TextHeight(ParticleHint, w);
            }
            return h + 4f;
        }

        private void DrawParamsContent(Rect r)
        {
            float x = r.x;
            float y = r.y;
            float w = r.width;

            if (_currentSystem == 0) y = DrawMotionParams(x, y, w);
            else if (_currentSystem == 1) y = DrawRopeParams(x, y, w);
            else y = DrawParticleParams(x, y, w);
        }

        private float DrawMotionParams(float x, float y, float w)
        {
            if (_subTab == 0)
            {
                GUI.Label(new Rect(x, y, w, LineH), "a. 抛物线效果", _tip); y += LineH;
                y = Field(x, y, w, "地面摩擦", _settings.GroundFriction, 0f, 1f, "F2",
                    v => _settings.GroundFriction = v);
                y = Field(x, y, w, "拖拽灵敏度", _motion.VelocityPerUnit, 0.5f, 12f, "F1",
                    v => _motion.VelocityPerUnit = v);
                y = Field(x, y, w, "点击阈值", _motion.DeadZone, 0.05f, 1f, "F2",
                    v => _motion.DeadZone = v);
                y = Field(x, y, w, "最大初速", _motion.MaxSpeed, 2f, 40f, "F0",
                    v => _motion.MaxSpeed = v);
                y = Wrap(x, y, w, "操作：点“创建”后，在空白处按下并拖拽，方向与速度同鼠标；轻点则自由落体。默认触地反弹，顶部“反弹”按钮可开关。");
            }
            else if (_subTab == 1)
            {
                GUI.Label(new Rect(x, y, w, LineH), "b. 匀速直线效果（无重力）", _tip); y += LineH;
                bool bounce = GUI.Toggle(new Rect(x, y, w, FieldH),
                    _motion.BounceForNewLinear, "新建匀速方块带反弹标记", _toggle);
                if (bounce != _motion.BounceForNewLinear) _motion.BounceForNewLinear = bounce;
                y += FieldH;
                if (GUI.Button(new Rect(x, y, w, BtnH), "切换最近方块的反弹状态", _btn))
                    _motion.ToggleLastBounce();
                y += FieldH;
                y = Wrap(x, y, w, "操作：点“创建”后按下并拖拽，方块沿鼠标方向匀速飞出；反弹块碰地交换上下速度。");
            }
            else
            {
                GUI.Label(new Rect(x, y, w, LineH), "c. 弹簧效果", _tip); y += LineH;
                y = Field(x, y, w, "弹簧系数 k", _motion.SpringConstant, 1f, 200f, "F0",
                    v => _motion.SpringConstant = v);
                y = Field(x, y, w, "弹簧原长", _motion.SpringRestLength, 0.5f, 8f, "F1",
                    v => _motion.SpringRestLength = v);
                y = Field(x, y, w, "阻尼", _motion.SpringDamping, 0f, 10f, "F1",
                    v => _motion.SpringDamping = v);
                y = Wrap(x, y, w, _motion.SpringHint);
            }
            return y;
        }

        private float DrawRopeParams(float x, float y, float w)
        {
            GUI.Label(new Rect(x, y, w, LineH), "柔体绳索 · 黑色球体节点 + 蓝色直线 · 直径 3cm", _tip);
            y += LineH;
            y = Field(x, y, w, "绳索长度", _rope.RopeLength, 1f, 10f, "F1", v => _rope.RopeLength = v);
            y = Wrap(x, y, w, "节点：1.0→4 个，每 +0.25 增加 1 个，不足则均分。");
            y = Wrap(x, y, w, "操作：点“创建”后放置黑点；开始后手拉手式自然摇摆，蓝线只显示球间极限距离；拖动某个球会逐级带动上下邻居。");
            return y;
        }

        private float DrawParticleParams(float x, float y, float w)
        {
            GUI.Label(new Rect(x, y, w, LineH), "粒子发射器（新建参数）", _tip); y += LineH;
            // 这里始终编辑“新建模板”，与抛物线/匀速的反弹开关一样：
            // 每个发射器在创建瞬间克隆一份固定配置，之后改模板只影响后续新建的发射器，
            // 已生成的发射器不受影响（仅位置/方向可拖改）。面板全程可编辑，不禁用。
            EmitterConfig target = _particles.Template;

            Color c = target.Color;
            c.r = SliderValue(x, y, w, "颜色 R", c.r, 0f, 1f, "F2"); y += FieldH;
            c.g = SliderValue(x, y, w, "颜色 G", c.g, 0f, 1f, "F2"); y += FieldH;
            c.b = SliderValue(x, y, w, "颜色 B", c.b, 0f, 1f, "F2"); y += FieldH;
            target.Color = c;

            y = Field(x, y, w, "粒子大小", target.Size, 0.02f, 0.5f, "F2", v => target.Size = v);
            y = Field(x, y, w, "发射速度", target.Speed, 0f, 20f, "F1", v => target.Speed = v);
            y = Field(x, y, w, "存在时间(s)", target.Life, 0.2f, 10f, "F1", v => target.Life = v);

            GUI.Label(new Rect(x, y, 108f, FieldH), "时长 分/秒", _tip);
            _minutes = GUI.TextField(new Rect(x + 112f, y, 60f, BtnH), _minutes, _field);
            _seconds = GUI.TextField(new Rect(x + 178f, y, 60f, BtnH), _seconds, _field);
            ApplyEmitTime(target);
            y += FieldH;

            bool gravity = GUI.Toggle(new Rect(x, y, w, FieldH), target.UseGravity, "受重力", _toggle);
            if (gravity != target.UseGravity) target.UseGravity = gravity; y += FieldH;
            bool friction = GUI.Toggle(new Rect(x, y, w, FieldH), target.UseFriction, "受地面摩擦力", _toggle);
            if (friction != target.UseFriction) target.UseFriction = friction; y += FieldH;
            bool bounce = GUI.Toggle(new Rect(x, y, w, FieldH), target.Bounce, "碰地反弹", _toggle);
            if (bounce != target.Bounce) target.Bounce = bounce; y += FieldH;

            y = Wrap(x, y, w, ParticleHint);
            return y;
        }

        private float Wrap(float x, float y, float w, string text)
        {
            float h = TextHeight(text, w);
            GUI.Label(new Rect(x, y, w, h), text, _tip);
            return y + h + 2f;
        }

        private float Field(float x, float y, float w, string label, float value,
            float min, float max, string format, Action<float> setter)
        {
            float next = SliderValue(x, y, w, label, value, min, max, format);
            if (!Mathf.Approximately(next, value)) setter(next);
            return y + FieldH;
        }

        private float SliderValue(float x, float y, float w, string label, float value,
            float min, float max, string format)
        {
            value = Safe(value, min, max);
            GUI.Label(new Rect(x, y, 108f, FieldH), label, _tip);
            float next = GUI.HorizontalSlider(new Rect(x + 112f, y + 4f, w - 112f - 48f, 12f),
                value, min, max, _slider, _thumb);
            next = Safe(next, min, max);
            GUI.Label(new Rect(x + w - 46f, y, 46f, FieldH), next.ToString(format), _inline);
            return next;
        }

        private static float Safe(float value, float min, float max)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) return min;
            return Mathf.Clamp(value, min, max);
        }
    }
}
