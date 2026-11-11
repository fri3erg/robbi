using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace AsteTarisio.Ui
{
    /// <summary>Progress shown as amber varnish slowly filling a violin f-hole.</summary>
    public partial class FHoleLoader : UserControl
    {
        // The hole spans roughly y = 20 (top of upper eye) to y = 200 (bottom of lower eye).
        private const double EmptyTop = 202;
        private const double FullTop = 16;

        public static readonly DependencyProperty ProgressProperty = DependencyProperty.Register(
            nameof(Progress), typeof(double), typeof(FHoleLoader), new PropertyMetadata(0.0, OnProgressChanged));

        public static readonly DependencyProperty IsRunningProperty = DependencyProperty.Register(
            nameof(IsRunning), typeof(bool), typeof(FHoleLoader), new PropertyMetadata(false, OnIsRunningChanged));

        public FHoleLoader()
        {
            InitializeComponent();
        }

        /// <summary>0 = empty, 1 = full.</summary>
        public double Progress
        {
            get => (double)GetValue(ProgressProperty);
            set => SetValue(ProgressProperty, value);
        }

        /// <summary>The varnish surface moves gently only while work is in progress.</summary>
        public bool IsRunning
        {
            get => (bool)GetValue(IsRunningProperty);
            set => SetValue(IsRunningProperty, value);
        }

        private static void OnProgressChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var self = (FHoleLoader)d;
            double p = Math.Max(0, Math.Min(1, (double)e.NewValue));
            double top = EmptyTop - (EmptyTop - FullTop) * p;
            var anim = new DoubleAnimation(top, TimeSpan.FromMilliseconds(700))
            {
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
            };
            self.Varnish.BeginAnimation(Canvas.TopProperty, anim);
        }

        private static void OnIsRunningChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var self = (FHoleLoader)d;
            if ((bool)e.NewValue)
            {
                var wave = new DoubleAnimation(0, -40, TimeSpan.FromSeconds(2.4)) { RepeatBehavior = RepeatBehavior.Forever };
                self.WaveShift.BeginAnimation(TranslateTransform.XProperty, wave);
            }
            else
            {
                self.WaveShift.BeginAnimation(TranslateTransform.XProperty, null);
            }
        }
    }
}
