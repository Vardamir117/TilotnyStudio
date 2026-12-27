
namespace TilotnyStudio
{
    partial class HighlightPick
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(HighlightPick));
            this.HighlightCancelButton = new System.Windows.Forms.Button();
            this.HighlightAcceptButton = new System.Windows.Forms.Button();
            this.HighlightListBox = new System.Windows.Forms.ListBox();
            this.HighlightPictureBox = new System.Windows.Forms.PictureBox();
            ((System.ComponentModel.ISupportInitialize)(this.HighlightPictureBox)).BeginInit();
            this.SuspendLayout();
            // 
            // HighlightCancelButton
            // 
            this.HighlightCancelButton.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
            this.HighlightCancelButton.Font = new System.Drawing.Font("Microsoft Sans Serif", 12F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.HighlightCancelButton.Location = new System.Drawing.Point(329, 428);
            this.HighlightCancelButton.Name = "HighlightCancelButton";
            this.HighlightCancelButton.Size = new System.Drawing.Size(115, 31);
            this.HighlightCancelButton.TabIndex = 61;
            this.HighlightCancelButton.Text = "Cancel";
            this.HighlightCancelButton.UseVisualStyleBackColor = true;
            this.HighlightCancelButton.Click += new System.EventHandler(this.HighlightCancelButton_Click);
            // 
            // HighlightAcceptButton
            // 
            this.HighlightAcceptButton.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
            this.HighlightAcceptButton.Font = new System.Drawing.Font("Microsoft Sans Serif", 12F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.HighlightAcceptButton.Location = new System.Drawing.Point(459, 428);
            this.HighlightAcceptButton.Name = "HighlightAcceptButton";
            this.HighlightAcceptButton.Size = new System.Drawing.Size(115, 31);
            this.HighlightAcceptButton.TabIndex = 60;
            this.HighlightAcceptButton.Text = "Accept";
            this.HighlightAcceptButton.UseVisualStyleBackColor = true;
            this.HighlightAcceptButton.Click += new System.EventHandler(this.HighlightAcceptButton_Click);
            // 
            // HighlightListBox
            // 
            this.HighlightListBox.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) 
            | System.Windows.Forms.AnchorStyles.Left)));
            this.HighlightListBox.FormattingEnabled = true;
            this.HighlightListBox.Location = new System.Drawing.Point(12, 5);
            this.HighlightListBox.Name = "HighlightListBox";
            this.HighlightListBox.Size = new System.Drawing.Size(245, 459);
            this.HighlightListBox.TabIndex = 59;
            this.HighlightListBox.SelectedIndexChanged += new System.EventHandler(this.HighlightListBox_SelectedIndexChanged);
            // 
            // HighlightPictureBox
            // 
            this.HighlightPictureBox.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) 
            | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
            this.HighlightPictureBox.Location = new System.Drawing.Point(263, 5);
            this.HighlightPictureBox.Name = "HighlightPictureBox";
            this.HighlightPictureBox.Size = new System.Drawing.Size(311, 417);
            this.HighlightPictureBox.TabIndex = 58;
            this.HighlightPictureBox.TabStop = false;
            // 
            // HighlightPick
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(586, 471);
            this.Controls.Add(this.HighlightCancelButton);
            this.Controls.Add(this.HighlightAcceptButton);
            this.Controls.Add(this.HighlightListBox);
            this.Controls.Add(this.HighlightPictureBox);
            this.Icon = ((System.Drawing.Icon)(resources.GetObject("$this.Icon")));
            this.Name = "HighlightPick";
            this.Text = "Highlight Pick";
            this.Load += new System.EventHandler(this.HighlightPick_Load);
            ((System.ComponentModel.ISupportInitialize)(this.HighlightPictureBox)).EndInit();
            this.ResumeLayout(false);

        }

        #endregion

        private System.Windows.Forms.Button HighlightCancelButton;
        private System.Windows.Forms.Button HighlightAcceptButton;
        private System.Windows.Forms.ListBox HighlightListBox;
        private System.Windows.Forms.PictureBox HighlightPictureBox;
    }
}