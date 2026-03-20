using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace HitsudanCanvas;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
    private readonly HitsudanCanvas.Controls.TouchGestureRecognizer _gestureRecognizer;
    private Button? _activeColorButton;
    private Button? _activeThicknessButton;

    public MainWindow()
    {
        InitializeComponent();
        this.Loaded += MainWindow_Loaded;
        _gestureRecognizer = new();
        
        // UIElementのイベントをRecognizerに転送
        this.PreviewStylusDown += (s, e) => 
        {
            _gestureRecognizer.HandleStylusDown(e);
            if (_gestureRecognizer.CurrentTouchCount >= 2)
            {
                // 複数指のときは描画をキャンセル・無効化
                hitsudanInkCanvas.EditingMode = InkCanvasEditingMode.None;
            }
        };
        this.PreviewStylusUp += (s, e) => 
        {
            _gestureRecognizer.HandleStylusUp(e);
            if (_gestureRecognizer.CurrentTouchCount < 2)
            {
                // 指が1本以下になったら描画を有効化
                hitsudanInkCanvas.EditingMode = InkCanvasEditingMode.Ink;
            }
        };

        _gestureRecognizer.OnTwoFingerDoubleTap += GestureRecognizer_TwoFingerDoubleTap;
        _gestureRecognizer.OnTwoFingerDoubleTapAndHold += GestureRecognizer_TwoFingerDoubleTapAndHold;
        // マウス右クリック（およびペンのバレルボタン）でのジェスチャー処理
        this.PreviewMouseRightButtonDown += MainWindow_PreviewMouseRightButtonDown;
        this.PreviewMouseRightButtonUp += MainWindow_PreviewMouseRightButtonUp;
    }

    private DispatcherTimer? _rightClickHoldTimer;
    private bool _isRightClickHeld;
    private Point _rightClickPos;

    private void MainWindow_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            _rightClickPos = e.GetPosition(RootGrid);
            _isRightClickHeld = false;

            _rightClickHoldTimer?.Stop();
            _rightClickHoldTimer = new() { Interval = TimeSpan.FromMilliseconds(500) };
            _rightClickHoldTimer.Tick += (s, ev) =>
            {
                _rightClickHoldTimer.Stop();
                _isRightClickHeld = true;
                // 長押し: 180度回転
                RootRotation.Angle = RootRotation.Angle == 0 ? 180 : 0;
            };
            _rightClickHoldTimer.Start();

            e.Handled = true;
        }
    }

    private void MainWindow_PreviewMouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_rightClickHoldTimer != null && _rightClickHoldTimer.IsEnabled)
        {
            _rightClickHoldTimer.Stop();
            if (!_isRightClickHeld)
            {
                // 短いダブルクリック: 全消去
                TriggerClearRipple(_rightClickPos);
            }
        }
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        CheckAndShowFirstLaunchGuide();
        
        SetActiveColorButton(BtnColorBlack);
        SetActiveThicknessButton(BtnThicknessMedium);
    }

    private void SetActiveColorButton(Button btn)
    {
        if (_activeColorButton != null)
        {
            _activeColorButton.BorderThickness = new(1);
            _activeColorButton.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FFCCCCCC"));
        }
        _activeColorButton = btn;
        if (_activeColorButton != null)
        {
            _activeColorButton.BorderThickness = new(3);
            _activeColorButton.BorderBrush = Brushes.DarkGray;
        }
    }

    private void SetActiveThicknessButton(Button btn)
    {
        if (_activeThicknessButton != null)
        {
            _activeThicknessButton.BorderThickness = new(1);
            _activeThicknessButton.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FFCCCCCC"));
        }
        _activeThicknessButton = btn;
        if (_activeThicknessButton != null)
        {
            _activeThicknessButton.BorderThickness = new(3);
            _activeThicknessButton.BorderBrush = Brushes.DarkGray;
        }
    }

    private void CheckAndShowFirstLaunchGuide()
    {
        string markerFile = System.IO.Path.Combine(System.AppDomain.CurrentDomain.BaseDirectory, ".first_launch_done");
        if (!System.IO.File.Exists(markerFile))
        {
            var guideWindow = new FirstLaunchGuideWindow { Owner = this };
            guideWindow.ShowDialog();

            try
            {
                System.IO.File.WriteAllText(markerFile, "done");
            }
            catch { }
        }
    }

    private void GestureRecognizer_TwoFingerDoubleTap(Point centerPoint)
    {
        TriggerClearRipple(centerPoint);
    }

    private void GestureRecognizer_TwoFingerDoubleTapAndHold(Point centerPoint)
    {
        // 180度回転
        RootRotation.Angle = RootRotation.Angle == 0 ? 180 : 0;
    }

    private void GestureRecognizer_ThreePointDoubleTap()
    {
        RootRotation.Angle = RootRotation.Angle == 0 ? 180 : 0;
    }

    private void ColorButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.Tag is string colorString)
        {
            try
            {
                var color = (Color)ColorConverter.ConvertFromString(colorString);
                hitsudanInkCanvas.DefaultDrawingAttributes.Color = color;
                SetActiveColorButton(button);
            }
            catch { }
        }
    }

    private void ThicknessButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.Tag is string thicknessString && double.TryParse(thicknessString, out double thickness))
        {
            hitsudanInkCanvas.DefaultDrawingAttributes.Width = thickness;
            hitsudanInkCanvas.DefaultDrawingAttributes.Height = thickness;
            SetActiveThicknessButton(button);
        }
    }

    private void ClearButton_Click(object sender, RoutedEventArgs e)
    {
        Point center = new(RootGrid.ActualWidth / 2, RootGrid.ActualHeight / 2);
        TriggerClearRipple(center);
    }

    private void TriggerClearRipple(Point origin)
    {
        // 先に線を消す
        hitsudanInkCanvas.Strokes.Clear();

        // 過去のアニメーション値をリセットして確実に見えるようにする
        RippleEffect.BeginAnimation(UIElement.OpacityProperty, null);
        RippleScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        RippleScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);

        RippleEffect.Opacity = 1.0;
        RippleEffect.Visibility = Visibility.Visible;
        
        // 画面全体を覆うのに必要な最大スケールを計算 (Ellipseの基本サイズが100x100前提)
        double maxDist = Math.Sqrt(Math.Pow(RootGrid.ActualWidth, 2) + Math.Pow(RootGrid.ActualHeight, 2));
        double targetScale = (maxDist / 50.0) * 1.2;

        Canvas.SetLeft(RippleEffect, origin.X - 50);
        Canvas.SetTop(RippleEffect, origin.Y - 50);

        // 拡大アニメーション (素早く広がる)
        DoubleAnimation scaleAnim = new(0, targetScale, TimeSpan.FromMilliseconds(300))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };
        RippleScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleAnim);
        RippleScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleAnim);

        // フェードアウトアニメーション (広がりつつ同時に消えていく)
        DoubleAnimation opacityAnim = new(0.5, 0, TimeSpan.FromMilliseconds(400));
        opacityAnim.Completed += (s, ev) => 
        {
            RippleEffect.Visibility = Visibility.Collapsed;
        };
        RippleEffect.BeginAnimation(UIElement.OpacityProperty, opacityAnim);
    }

    private void RotateButton_Click(object sender, RoutedEventArgs e)
    {
        RootRotation.Angle = RootRotation.Angle == 0 ? 180 : 0;
    }
}

