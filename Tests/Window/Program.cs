using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

static class Program
{
    [STAThread]
    static void Main()
    {
        var brush = new SolidColorBrush(Colors.DarkCyan);
        var window = new Window { Title = "FrameScope smoke test", Width = 480, Height = 300, Background = brush };
        brush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(Colors.Gold, TimeSpan.FromSeconds(1))
        {
            AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever
        });
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(12) };
        timer.Tick += (_, _) => window.Close();
        timer.Start();
        new Application().Run(window);
    }
}