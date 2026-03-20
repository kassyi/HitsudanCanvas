using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace HitsudanCanvas.Controls
{
    /// <summary>
    /// 人間の指の着地ズレ（時間差）を許容し、多点ダブルタップを高精度に認識するクラス。
    /// 【重要】WPFのイベント昇格仕様を回避するため、Touchではなく PreviewStylus イベントから呼び出してください。
    /// </summary>
    public class TouchGestureRecognizer
    {
        // ジェスチャー判定の閾値（人間の操作感に合わせて微調整可能）
        private const int DoubleTapTimeMs = 400; // 1回目と2回目のタップ間隔の許容時間
        private const int TapDurationMs = 300;   // 指が触れてから離れるまでのタップ許容時間（長押し防止）
        private const int HoldDurationMs = 500;  // 長押しと判定するまでの時間（ミリ秒）

        // 状態管理（指の取りこぼしを防ぐため、単純な数値の増減ではなくTouchDeviceのIDで正確に管理する）
        private readonly HashSet<int> _activeTouchIds = new();
        public int CurrentTouchCount => _activeTouchIds.Count;
        private int _maxTouchCountInCurrentTap = 0;

        private int _lastTapMaxTouchCount = 0;
        private DateTime _lastTapCompleteTime = DateTime.MinValue;
        private DateTime _currentTapStartTime = DateTime.MinValue;

        private DispatcherTimer? _holdTimer;
        private Point _currentTapCenter;
        private IInputElement? _referenceElement;
        private bool _isHoldingTapProcessed = false;

        // 外部（MainWindow等）に通知するイベント
        public event Action<Point>? OnTwoFingerDoubleTap;
        public event Action<Point>? OnTwoFingerDoubleTapAndHold;
        public event Action? OnThreeFingerDoubleTap;

        public TouchGestureRecognizer(IInputElement? referenceElement = null)
        {
            _referenceElement = referenceElement;
        }

        /// <summary>
        /// UIElementの PreviewStylusDown イベントハンドラから呼び出します
        /// </summary>
        public void HandleStylusDown(StylusDownEventArgs e)
        {

            if (e.StylusDevice == null) return;

            // ペン入力は無視し、指による入力のみをカウントする
            if (e.StylusDevice.TabletDevice != null && e.StylusDevice.TabletDevice.Type != TabletDeviceType.Touch)
            {
                return;
            }

            // 同じ指が重複して登録されないようHashSetで安全に管理
            if (!_activeTouchIds.Add(e.StylusDevice.Id)) return;

            int currentTouchCount = _activeTouchIds.Count;

            if (currentTouchCount == 1)
            {
                // まっさらな状態から最初の指が触れた瞬間 ＝ 新しいタップアクションの開始
                _currentTapStartTime = DateTime.Now;
                _maxTouchCountInCurrentTap = 1;
                _isHoldingTapProcessed = false;

                _currentTapCenter = _referenceElement != null ? e.GetPosition(_referenceElement) : e.GetPosition(null);

                TimeSpan timeSinceLastTap = _currentTapStartTime - _lastTapCompleteTime;
                if (timeSinceLastTap.TotalMilliseconds <= DoubleTapTimeMs)
                {
                    StartHoldTimer();
                }
            }
            else
            {
                // タップ中（指が離れる前）に指が増えたら、最大タッチ数を更新
                if (currentTouchCount > _maxTouchCountInCurrentTap)
                {
                    _maxTouchCountInCurrentTap = currentTouchCount;
                }
            }
        }

        private void StartHoldTimer()
        {
            StopHoldTimer();
            _holdTimer = new() { Interval = TimeSpan.FromMilliseconds(HoldDurationMs) };
            _holdTimer.Tick += HoldTimer_Tick;
            _holdTimer.Start();
        }

        private void StopHoldTimer()
        {
            if (_holdTimer != null)
            {
                _holdTimer.Stop();
                _holdTimer.Tick -= HoldTimer_Tick;
                _holdTimer = null;
            }
        }

        private void HoldTimer_Tick(object? sender, EventArgs e)
        {
            StopHoldTimer();

            int intendedTouchCount = Math.Max(_lastTapMaxTouchCount, _maxTouchCountInCurrentTap);

            if (intendedTouchCount == 2 && CurrentTouchCount >= 2)
            {
                _isHoldingTapProcessed = true;
                OnTwoFingerDoubleTapAndHold?.Invoke(_currentTapCenter);
                ResetState();
            }
        }

        /// <summary>
        /// UIElementの PreviewStylusUp イベントハンドラから呼び出します
        /// </summary>
        public void HandleStylusUp(StylusEventArgs e)
        {
            if (e.StylusDevice == null) return;

            // ペン入力は無視
            if (e.StylusDevice.TabletDevice != null && e.StylusDevice.TabletDevice.Type != TabletDeviceType.Touch)
            {
                return;
            }

            // 離れた指をリストから確実に削除
            if (!_activeTouchIds.Remove(e.StylusDevice.Id)) return;

            int currentTouchCount = _activeTouchIds.Count;

            // 全ての指が画面から離れた瞬間 ＝ 1回のタップアクションが完了したとみなして判定処理へ
            if (currentTouchCount == 0)
            {
                StopHoldTimer();

                if (!_isHoldingTapProcessed)
                {
                    EvaluateTapComplete();
                }
                else
                {
                    ResetState();
                }
            }
        }

        private void EvaluateTapComplete()
        {
            DateTime now = DateTime.Now;
            TimeSpan tapDuration = now - _currentTapStartTime;

            // 1. まず、このアクションが「タップ」か「長押し（描画等）」かを判定
            if (tapDuration.TotalMilliseconds <= TapDurationMs)
            {
                TimeSpan timeSinceLastTap = now - _lastTapCompleteTime;

                // 2. 前回のタップ完了から短時間であれば「ダブルタップ」として成立
                if (timeSinceLastTap.TotalMilliseconds <= DoubleTapTimeMs)
                {
                    // 【最重要】1回目と2回目のタップで多かった方の指の数を採用し、人間のブレを吸収する
                    int intendedTouchCount = Math.Max(_lastTapMaxTouchCount, _maxTouchCountInCurrentTap);

                    // 意図された指の数に応じてイベント発火
                    if (intendedTouchCount == 2)
                    {
                        OnTwoFingerDoubleTap?.Invoke(_currentTapCenter);
                    }
                    else if (intendedTouchCount >= 3)
                    {
                        OnThreeFingerDoubleTap?.Invoke();
                    }

                    // ジェスチャー完了後は状態をリセット
                    ResetState();
                }
                else
                {
                    // ダブルタップ成立までの時間が空きすぎている場合、今回のタップを「1回目のタップ」として記録
                    _lastTapCompleteTime = now;
                    _lastTapMaxTouchCount = _maxTouchCountInCurrentTap;
                }
            }
            else
            {
                // タップではなく、ペンでの描画や長押しだった場合は状態をリセット
                ResetState();
            }
        }

        /// <summary>
        /// 外部（画面外への指の移動など）でタッチが強制キャンセルされた際に呼び出します
        /// </summary>
        public void ResetState()
        {
            _activeTouchIds.Clear();
            _lastTapCompleteTime = DateTime.MinValue;
            _lastTapMaxTouchCount = 0;
            _maxTouchCountInCurrentTap = 0;
            _isHoldingTapProcessed = false;
            StopHoldTimer();
        }
    }
}