using System.Drawing;
using System.Windows.Forms;

namespace IslandOutposts
{
    internal sealed class MainForm : Form
    {
        public MainForm()
        {
            Text = "Островные форпосты";
            ClientSize = new Size(900, 600);
            StartPosition = FormStartPosition.CenterScreen;
        }
    }
}
