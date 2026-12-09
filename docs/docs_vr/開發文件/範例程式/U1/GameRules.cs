using System;
using System.Collections.Generic;
using System.Linq;

// 教學用純 C# 核心：不依賴 XR、材質、網頁或音訊套件。
namespace AudioBugs.Tutorial
{
    public enum GamePhase { Ready, Intro, Tutorial, Active, Return, Recycling, ExitRoute, EndingVideo, ThankYou, Ending, AutoReturn }

    public sealed class BugState
    {
        internal const float StageSeconds = 3f;
        public string Id;
        public int Point;
        public int Variant;
        public float ScanSeconds { get; private set; }
        public float CaptureSeconds { get; private set; }
        public float VoiceAge = -1f;
        public bool Suspended;
        public float MotionSeconds;
        public float ScanProgress => ScanSeconds / StageSeconds;
        public float CaptureProgress => CaptureSeconds / StageSeconds;
        public bool ScanComplete => ScanSeconds >= StageSeconds;
        public float Progress => CaptureProgress;
        public float Gain => 1f - CaptureProgress;
        public float VoiceVisibility => VoiceAge < 0f || VoiceAge >= 4f ? 0f
            : VoiceAge <= 3f ? VoiceAge / 3f : 4f - VoiceAge;
        public float Visibility => Suspended ? 0f : Math.Max(ScanProgress, VoiceVisibility);

        internal void AdvanceInteraction(float delta, bool captureHeld)
        {
            float scanTime = Math.Min(delta, StageSeconds - ScanSeconds);
            ScanSeconds = Math.Min(StageSeconds, ScanSeconds + scanTime);
            if (captureHeld && ScanComplete)
                CaptureSeconds = Math.Min(StageSeconds, CaptureSeconds + (delta - scanTime));
        }
    }

    public sealed class GameRules
    {
        public const int CaptureLimit = 5;
        public const int ConcurrentGroupLimit = 3;
        public const int DefaultSpawnPointCount = 9;
        public const float RainStartsAt = 120f;
        public const float RainEndsAt = 240f;
        public const float ExitRouteSecondsLimit = 90f;
        private static readonly string[] VariantCodes = { "A1", "A2", "A3", "B1", "B2", "B3", "C1", "C2", "C3", "B4", "A4" };
        private static readonly int[] RegularVariants = { 0, 1, 2, 3, 4, 5, 9, WalkingVariant };
        private static readonly float[] SanLossPerMinute = { 15f, 10f, 8f, 6f, 3f, 1f };
        private static readonly int[] RainVariants = { RainVariant };
        public const int RainVariant = 6;
        public const int WalkingVariant = 10;
        public const int VariantSlotCount = 11;
        public static int CurrentVariantCount => RegularVariants.Length + RainVariants.Length;
        private int[] pointVariants;
        private readonly Random random;
        private readonly HashSet<int> appeared = new HashSet<int>();
        private readonly HashSet<int> usedPoints = new HashSet<int>();
        private readonly List<BugState> groups = new List<BugState>();
        private readonly List<int> collected = new List<int>();
        private int spawnPointCount = DefaultSpawnPointCount;
        private string weatherCapture;
        private float sanAtRecycle;
        public IReadOnlyList<BugState> Groups => groups;
        public IReadOnlyList<int> Collected => collected;
        public GamePhase Phase { get; private set; } = GamePhase.Ready;
        public bool Paused { get; private set; }
        public bool StationVisited { get; private set; }
        public bool CanRecycle => Phase == GamePhase.Return || (Phase == GamePhase.Active && collected.Count > 0);
        public bool LetterOpened { get; private set; }
        public float ExplorationSeconds { get; private set; }
        public float ExitRouteSeconds { get; private set; }
        public bool IsRaining { get; private set; }
        public int LetterTier => GetLetterTier(collected.Count);
        public float SanValue { get; private set; } = 100f;
        public int San => (int)Math.Ceiling(SanValue);
        public bool TutorialCaptured { get; private set; }
        public static int GetLetterTier(int count)
        {
            if (count < 0 || count > CaptureLimit) return 0;
            return count <= 2 ? 1 : 2;
        }

        public GameRules(int? seed = null) { random = seed.HasValue ? new Random(seed.Value) : new Random(); }

        public bool Begin()
        {
            if (Phase != GamePhase.Ready) return false;
            Phase = GamePhase.Tutorial;
            return true;
        }

        public bool CompleteIntro()
        {
            if (Paused || Phase != GamePhase.Intro) return false;
            Phase = GamePhase.Tutorial;
            return true;
        }

        public static string VariantCode(int index) => VariantCodes[index];
        public static int VariantIndex(string code) => Array.IndexOf(VariantCodes, code);
        public static bool IsCurrentVariant(int index) => index == RainVariant || Array.IndexOf(RegularVariants, index) >= 0;

        public bool SpawnTutorialTarget(int variant)
        {
            if (Paused || Phase != GamePhase.Tutorial || TutorialCaptured || groups.Count != 0 || !IsCurrentVariant(variant))
                return false;
            groups.Add(new BugState { Id = Guid.NewGuid().ToString("N"), Point = -1, Variant = variant });
            return true;
        }

        public string TickTutorial(float delta, string aimedId, bool captureHeld)
        {
            if (Paused || Phase != GamePhase.Tutorial || !IsValidDelta(delta)) return null;
            var target = groups.Find(group => group.Id == aimedId);
            if (target == null) return null;
            target.AdvanceInteraction(delta, captureHeld);
            if (target.CaptureProgress < 1f) return null;
            groups.Remove(target);
            TutorialCaptured = true;
            return target.Id;
        }

        public bool CompleteTutorial(int? firstPoint = null, int pointCount = DefaultSpawnPointCount,
            int[] configuredPointVariants = null, bool developmentSkip = false)
        {
            if (Paused || Phase != GamePhase.Tutorial || (!TutorialCaptured && !developmentSkip) || pointCount < ConcurrentGroupLimit)
                return false;
            if (configuredPointVariants != null && (configuredPointVariants.Length != pointCount
                || configuredPointVariants.Any(index => !IsCurrentVariant(index)))) return false;
            spawnPointCount = pointCount;
            pointVariants = configuredPointVariants;
            groups.Clear();
            Phase = GamePhase.Active;
            SpawnOne(firstPoint);
            for (int i = 1; i < ConcurrentGroupLimit; i++) SpawnOne();
            return true;
        }

        public void SetPaused(bool paused) { Paused = paused; }
        // 只接受 I1 已落盤的完整成功成果；不從 UI 文字重建進行中的遊戲。
        public bool RestoreCompleted(int[] variants) {
            if (Phase != GamePhase.Ready || variants == null || GetLetterTier(variants.Length) == 0
                || variants.Distinct().Count() != variants.Length
                || variants.Any(i => i < 0 || i >= VariantSlotCount)) return false;
            collected.AddRange(variants); foreach (var variant in variants) appeared.Add(variant);
            LetterOpened = true;
            Phase = GamePhase.Ending; return true;
        }

        // 只有已經通過 AEC/VAD 或開發事件的發聲才呼叫此方法。
        public bool Reveal(IEnumerable<string> eligibleIds)
        {
            if (Paused || Phase != GamePhase.Active) return false;
            var ids = new HashSet<string>(eligibleIds);
            foreach (var group in groups)
                if (!group.Suspended && ids.Contains(group.Id)) group.VoiceAge = 0f;
            return true;
        }

        public string Tick(float delta, string aimedId, bool captureHeld)
        {
            if (Paused || Phase != GamePhase.Active || !IsValidDelta(delta)) return null;
            if (weatherCapture != null && (!captureHeld || weatherCapture != aimedId)) {
                var interrupted = groups.Find(group => group.Id == weatherCapture);
                if (interrupted != null) {
                    if (IsRaining) interrupted.Suspended = true;
                    else groups.Remove(interrupted);
                }
                weatherCapture = null;
            }

            string captured = null;
            while (delta > 0f && Phase == GamePhase.Active) {
                float boundary = ExplorationSeconds < RainStartsAt ? RainStartsAt
                    : IsRaining ? RainEndsAt : float.PositiveInfinity;
                float toWeather = boundary - ExplorationSeconds;
                float loss = SanLossPerMinute[collected.Count] / 60f;
                float toZero = SanValue / loss;
                var target = groups.Find(group => group.Id == aimedId && !group.Suspended);
                var captureTarget = captureHeld && target?.ScanComplete == true ? target : null;
                float toScan = target != null && !target.ScanComplete
                    ? BugState.StageSeconds - target.ScanSeconds : float.PositiveInfinity;
                float toCapture = captureTarget != null
                    ? BugState.StageSeconds - captureTarget.CaptureSeconds : float.PositiveInfinity;
                float step = Math.Min(Math.Min(delta, toWeather), Math.Min(toZero, Math.Min(toScan, toCapture)));
                delta -= step;
                ExplorationSeconds = step >= toWeather ? boundary : ExplorationSeconds + step;
                SanValue = Math.Max(0f, SanValue - step * loss);
                target?.AdvanceInteraction(step, captureHeld);
                foreach (var group in groups)
                    if (!group.Suspended && group.VoiceAge >= 0f) group.VoiceAge += step;

                if (step >= toZero || SanValue <= 0f) {
                    SanValue = 0f;
                    BeginReturn();
                    break;
                }
                if (step >= toWeather) ChangeWeather(boundary == RainStartsAt, captureTarget);
                if (captureTarget != null && step >= toCapture) {
                    captured = captureTarget.Id;
                    groups.Remove(captureTarget);
                    if (weatherCapture == captured) weatherCapture = null;
                    collected.Add(captureTarget.Variant);
                    if (collected.Count >= CaptureLimit) BeginReturn();
                    else RefillRegularGroups();
                }
            }
            return captured;
        }

        private static bool IsValidDelta(float delta) => delta > 0f && !float.IsNaN(delta) && !float.IsInfinity(delta);

        private void ChangeWeather(bool raining, BugState captureTarget)
        {
            IsRaining = raining;
            weatherCapture = null;
            if (raining) {
                foreach (var group in groups) {
                    group.Suspended = group != captureTarget || group.CaptureSeconds <= 0f;
                    if (!group.Suspended) weatherCapture = group.Id;
                }
                SpawnOne(rain: true);
                return;
            }

            foreach (var group in groups)
                group.Suspended = false;
            if (captureTarget != null && captureTarget.Variant == RainVariant && captureTarget.CaptureSeconds > 0f)
                weatherCapture = captureTarget.Id;
            groups.RemoveAll(group => group.Variant == RainVariant && group.Id != weatherCapture);
            RefillRegularGroups();
        }

        private void BeginReturn()
        {
            Phase = GamePhase.Return;
            IsRaining = false;
            weatherCapture = null;
            foreach (var group in groups) group.Suspended = true;
        }

        private void RefillRegularGroups()
        {
            if (IsRaining) return;
            int count = groups.Count(group => group.Variant != RainVariant);
            for (int i = count; i < ConcurrentGroupLimit; i++) SpawnOne();
        }

        private void SpawnOne(int? preferredPoint = null, bool rain = false)
        {
            if (Paused || Phase != GamePhase.Active || San <= 0) return;
            if (!rain && groups.Count(group => group.Variant != RainVariant) >= ConcurrentGroupLimit) return;
            var pool = rain ? RainVariants : RegularVariants;
            var variants = pool.Where(x => !appeared.Contains(x)).ToArray();
            var points = Enumerable.Range(0, spawnPointCount).Where(x => !usedPoints.Contains(x)
                && (pointVariants == null || variants.Contains(pointVariants[x]))).ToArray();
            if (variants.Length == 0 || points.Length == 0) return;
            int point = preferredPoint.HasValue && points.Contains(preferredPoint.Value)
                ? preferredPoint.Value : points[random.Next(points.Length)];
            int variant = pointVariants == null ? variants[random.Next(variants.Length)] : pointVariants[point];
            groups.Add(new BugState {
                Id = Guid.NewGuid().ToString("N"), Point = point,
                Variant = variant
            });
            appeared.Add(variant);
            usedPoints.Add(point);
        }

        public bool AuthorizeStation(bool validTracking, bool insideCircle, bool headNear, bool tipInside)
        {
            if (Paused || !CanRecycle || !validTracking || !insideCircle || !headNear || !tipInside)
                return false;
            StationVisited = true;
            return true;
        }

        public void InvalidateStation() { StationVisited = false; }

        public bool ConfirmRecycle(bool validTracking, bool insideCircle)
        {
            if (Paused || !CanRecycle || !StationVisited || !validTracking || !insideCircle)
                return false;
            Phase = GamePhase.Recycling;
            sanAtRecycle = SanValue;
            IsRaining = false;
            weatherCapture = null;
            // 收集清單保留供成果使用；場內剩餘群落在回收結算時退場。
            groups.Clear();
            StationVisited = false;
            return true;
        }

        public bool CompleteRepair()
        {
            if (Paused || Phase != GamePhase.Recycling) return false;
            SanValue = 100f;
            ExitRouteSeconds = 0f;
            Phase = GamePhase.ExitRoute;
            return true;
        }

        public bool TickExitRoute(float delta, bool insideExit)
        {
            if (Paused || Phase != GamePhase.ExitRoute || delta < 0f
                || float.IsNaN(delta) || float.IsInfinity(delta)) return false;
            if (insideExit) return ArriveAtExit(true);
            ExitRouteSeconds = Math.Min(ExitRouteSecondsLimit, ExitRouteSeconds + delta);
            if (ExitRouteSeconds < ExitRouteSecondsLimit) return false;
            Phase = GamePhase.AutoReturn;
            return true;
        }

        public bool ArriveAtExit(bool insideExit)
        {
            if (Paused || (Phase != GamePhase.ExitRoute && Phase != GamePhase.AutoReturn) || !insideExit)
                return false;
            Phase = GamePhase.EndingVideo;
            return true;
        }

        public void UpdateRepairProgress(float progress)
        {
            if (Paused || Phase != GamePhase.Recycling || float.IsNaN(progress)) return;
            float value = sanAtRecycle + (100f - sanAtRecycle) * Math.Max(0f, Math.Min(1f, progress));
            SanValue = Math.Max(SanValue, value);
        }

        public bool CompleteEndingVideo()
        {
            if (Paused || Phase != GamePhase.EndingVideo) return false;
            Phase = GamePhase.ThankYou;
            return true;
        }

        public bool OpenThankYou()
        {
            if (Paused || Phase != GamePhase.ThankYou || LetterOpened) return false;
            LetterOpened = true;
            return true;
        }

        public bool FinishThankYou()
        {
            if (Paused || Phase != GamePhase.ThankYou || !LetterOpened) return false;
            Phase = GamePhase.Ending;
            return true;
        }
    }
}
