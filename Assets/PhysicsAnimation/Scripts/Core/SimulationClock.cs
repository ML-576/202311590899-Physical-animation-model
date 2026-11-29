using System;
using UnityEngine;

namespace PhysicsAnimation
{
    public enum SimState
    {
        Stopped,   // 未点击“开始”：所有对象保持当前位置，仅保存初始速度等运动信息
        Running,   // 正在模拟
        Paused     // 暂停：保持当前状态，创建/拖拽等交互仍可用
    }

    /// <summary>
    /// 唯一的模拟时钟。它不修改 Time.timeScale（UI 与交互始终正常），
    /// 而是把倍率作为步长系数传给各系统的积分器。
    /// </summary>
    public sealed class SimulationClock : MonoBehaviour
    {
        public static SimulationClock Instance { get; private set; }

        public SimState State { get; private set; } = SimState.Stopped;
        public bool IsRunning => State == SimState.Running;

        [Range(0.1f, 2f)] public float Speed = 1f;

        public event Action<SimState> StateChanged;
        public event Action<float> SpeedChanged;

        private void Awake()
        {
            Instance = this;
        }

        public void StartSimulation()
        {
            State = SimState.Running;
            StateChanged?.Invoke(State);
        }

        public void PauseOrResume()
        {
            State = State == SimState.Paused ? SimState.Running : SimState.Paused;
            StateChanged?.Invoke(State);
        }

        /// <summary>直接暂停：暂停按钮只负责停止运动，不再切换为“继续”。</summary>
        public void Pause()
        {
            if (State == SimState.Paused) return;
            State = SimState.Paused;
            StateChanged?.Invoke(State);
        }

        public void Stop()
        {
            State = SimState.Stopped;
            StateChanged?.Invoke(State);
        }

        public void SetSpeed(float value)
        {
            Speed = Mathf.Clamp(value, 0.1f, 2f);
            SpeedChanged?.Invoke(Speed);
        }

        /// <summary>按倍率推进物理；固定最大子步长保证快倍率下弹簧/绳索依然稳定。</summary>
        public void Tick(Action<float> solver)
        {
            if (State != SimState.Running) return;

            float total = Mathf.Min(Time.deltaTime, 0.05f) * Speed;
            if (total <= 0f) return;

            const float maxStep = 1f / 120f;
            int steps = Mathf.Max(1, Mathf.CeilToInt(total / maxStep));
            float dt = total / steps;
            for (int i = 0; i < steps; i++) solver(dt);
        }
    }
}
