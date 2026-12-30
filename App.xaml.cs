using System.Windows;

namespace AnimekoWin;

public partial class App : Application
{
    private void OnStartup(object sender, StartupEventArgs e)
    {
        // 不做任何网络/IO 阻塞，主窗口构造只创建控件
        new MainWindow().Show();
    }
}
