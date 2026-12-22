using System;
using System.Windows.Forms;

namespace IslandOutposts
{
    internal static class Program
    {
        internal static string WindowTitle { get; } =
            $"Островные форпосты {typeof(Program).Assembly.GetName().Version.ToString(3)}";

        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new LobbyForm());
        }
    }
}
