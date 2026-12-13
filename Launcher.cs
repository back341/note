using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

[assembly: AssemblyTitle("启动便签")]
[assembly: AssemblyDescription("启动桌面便签主程序")]
[assembly: AssemblyProduct("桌面便签")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

internal static class Launcher
{
    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();

        string baseDirectory = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        if (string.IsNullOrEmpty(baseDirectory))
        {
            baseDirectory = Environment.CurrentDirectory;
        }

        string target = Path.Combine(baseDirectory, "桌面便签.exe");
        if (!File.Exists(target))
        {
            MessageBox.Show(
                "没有找到主程序：\r\n" + target,
                "启动便签",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return;
        }

        try
        {
            ProcessStartInfo startInfo = new ProcessStartInfo();
            startInfo.FileName = target;
            startInfo.WorkingDirectory = baseDirectory;
            startInfo.UseShellExecute = false;
            startInfo.CreateNoWindow = true;
            Process.Start(startInfo);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "启动桌面便签失败。\r\n\r\n" + ex.Message,
                "启动便签",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }
}
