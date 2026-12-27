using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using static SharedFunctions;

namespace TilotnyStudio
{
    public partial class HighlightPick : Form
    {
        public bool cancel = false;
        public string highlight;
        public entities entities;

        public HighlightPick()
        {
            InitializeComponent();
        }

        private void HighlightPick_Load(object sender, EventArgs e)
        {
            foreach (highlight hilite in entities.highlights)
            {
                if (hilite.name.Contains("Highlight_"))
                {
                    HighlightListBox.Items.Add(hilite);
                }
            }
        }

        private void HighlightAcceptButton_Click(object sender, EventArgs e)
        {
            if (HighlightListBox.SelectedItems.Count > 0)
            {
                highlight hilite = (highlight)HighlightListBox.SelectedItem;
                highlight = hilite.name;
            }
            else highlight = "";
            this.Close();
        }

        private void HighlightCancelButton_Click(object sender, EventArgs e)
        {
            cancel = true;
            this.Close();
        }

        private void HighlightListBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (HighlightListBox.SelectedItems.Count > 0)
            {
                highlight hilite = (highlight)HighlightListBox.SelectedItem;
                HighlightListBox.Text = hilite.name;
                HighlightPictureBox.Image = new Bitmap(HighlightPictureBox.Width, HighlightPictureBox.Height);
                if (hilite.texture != "")
                {
                    Bitmap pic = new Bitmap(50, 50);
                    string filepath = getModFile("Art\\Textures\\" + hilite.texture, entities);
                    if (filepath == "") filepath = getModFile("Art\\Textures\\" + hilite.texture.ToLower().Replace(".tga", ".dds"), entities);
                    try
                    {
                        pic = (Bitmap)Image.FromFile(filepath);
                    }
                    catch
                    {
                        try
                        {
                            pic = (Bitmap)(new TGA(readModBytesOrMeg(filepath, entities)));
                        }
                        catch
                        {

                        }
                        //todo DDS
                    };
                    Bitmap pic2 = new Bitmap(50, 50);
                    try
                    {
                        pic2 = (Bitmap)Image.FromFile(getModFile("Art\\Textures\\" + hilite.texture2, entities));
                    }
                    catch
                    {
                        try
                        {
                            pic2 = (Bitmap)(new TGA(readModBytesOrMeg("Art\\Textures\\" + hilite.texture2, entities)));
                        }
                        catch
                        {

                        }
                    };

                    // Create a Graphics object to do the drawing, *with the new bitmap as the target*
                    using (Graphics g = Graphics.FromImage(HighlightPictureBox.Image))
                    {
                        if (pic != null)
                        {
                            g.FillRectangle(new SolidBrush(Color.Black), 0, 0, pic.Width, pic.Height);
                            g.DrawImage(pic, new Point(0, 0));
                        }
                        if (pic2 != null)
                        {
                            if (pic is null) g.FillRectangle(new SolidBrush(Color.Black), 0, 0, pic2.Width, pic2.Height);
                            g.DrawImage(pic2, new Point(0, 0));
                        }
                    }
                    HighlightPictureBox.Tag = hilite.texture;
                }
            }

        }
    }
}
