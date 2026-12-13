
namespace PineTree.Dialogs
{
    partial class DialogResize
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
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(DialogResize));
            this.c1SplitContainer1 = new C1.Win.C1SplitContainer.C1SplitContainer();
            this.c1SplitterPanel1 = new C1.Win.C1SplitContainer.C1SplitterPanel();
            this.c1InputPanel1 = new C1.Win.C1InputPanel.C1InputPanel();
            this.rbPercent = new C1.Win.C1InputPanel.InputRadioButton();
            this.tbPercent = new C1.Win.C1InputPanel.InputNumericBox();
            this.inputLabelPercentPixel = new C1.Win.C1InputPanel.InputLabel();
            this.rbSize = new C1.Win.C1InputPanel.InputRadioButton();
            this.chkKeepRatio = new C1.Win.C1InputPanel.InputCheckBox();
            this.inputLabelPixel = new C1.Win.C1InputPanel.InputLabel();
            this.inputSeparator1 = new C1.Win.C1InputPanel.InputSeparator();
            this.inputLabelWidth = new C1.Win.C1InputPanel.InputLabel();
            this.tbWidth = new C1.Win.C1InputPanel.InputNumericBox();
            this.inputLabelWidthPixel = new C1.Win.C1InputPanel.InputLabel();
            this.inputLabelHeight = new C1.Win.C1InputPanel.InputLabel();
            this.tbHeight = new C1.Win.C1InputPanel.InputNumericBox();
            this.inputLabelHeightPixel = new C1.Win.C1InputPanel.InputLabel();
            this.c1Button2 = new C1.Win.C1Input.C1Button();
            this.c1Button1 = new C1.Win.C1Input.C1Button();
            ((System.ComponentModel.ISupportInitialize)(this.c1SplitContainer1)).BeginInit();
            this.c1SplitContainer1.SuspendLayout();
            this.c1SplitterPanel1.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.c1InputPanel1)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.c1Button2)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.c1Button1)).BeginInit();
            this.SuspendLayout();
            // 
            // c1SplitContainer1
            // 
            this.c1SplitContainer1.AutoSizeElement = C1.Framework.AutoSizeElement.Both;
            this.c1SplitContainer1.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(139)))), ((int)(((byte)(139)))), ((int)(((byte)(139)))));
            this.c1SplitContainer1.CollapsingAreaColor = System.Drawing.Color.FromArgb(((int)(((byte)(180)))), ((int)(((byte)(180)))), ((int)(((byte)(180)))));
            this.c1SplitContainer1.Dock = System.Windows.Forms.DockStyle.Fill;
            this.c1SplitContainer1.FixedLineColor = System.Drawing.Color.FromArgb(((int)(((byte)(82)))), ((int)(((byte)(82)))), ((int)(((byte)(82)))));
            this.c1SplitContainer1.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(0)))), ((int)(((byte)(0)))), ((int)(((byte)(0)))));
            this.c1SplitContainer1.HeaderForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(226)))), ((int)(((byte)(226)))), ((int)(((byte)(226)))));
            this.c1SplitContainer1.Location = new System.Drawing.Point(0, 0);
            this.c1SplitContainer1.Name = "c1SplitContainer1";
            this.c1SplitContainer1.Panels.Add(this.c1SplitterPanel1);
            this.c1SplitContainer1.Size = new System.Drawing.Size(309, 352);
            this.c1SplitContainer1.SplitterColor = System.Drawing.Color.FromArgb(((int)(((byte)(82)))), ((int)(((byte)(82)))), ((int)(((byte)(82)))));
            this.c1SplitContainer1.TabIndex = 0;
            this.c1SplitContainer1.ToolTipGradient = C1.Win.C1SplitContainer.ToolTipGradient.Vista;
            this.c1SplitContainer1.UseParentVisualStyle = false;
            // 
            // c1SplitterPanel1
            // 
            this.c1SplitterPanel1.Controls.Add(this.c1InputPanel1);
            this.c1SplitterPanel1.Controls.Add(this.c1Button2);
            this.c1SplitterPanel1.Controls.Add(this.c1Button1);
            this.c1SplitterPanel1.Height = 352;
            this.c1SplitterPanel1.Location = new System.Drawing.Point(0, 0);
            this.c1SplitterPanel1.Name = "c1SplitterPanel1";
            this.c1SplitterPanel1.Size = new System.Drawing.Size(309, 352);
            this.c1SplitterPanel1.TabIndex = 0;
            // 
            // c1InputPanel1
            // 
            this.c1InputPanel1.AutoSizeElement = C1.Framework.AutoSizeElement.Both;
            this.c1InputPanel1.Dock = System.Windows.Forms.DockStyle.Top;
            this.c1InputPanel1.Font = new System.Drawing.Font("맑은 고딕", 9F);
            this.c1InputPanel1.Items.Add(this.rbPercent);
            this.c1InputPanel1.Items.Add(this.tbPercent);
            this.c1InputPanel1.Items.Add(this.inputLabelPercentPixel);
            this.c1InputPanel1.Items.Add(this.rbSize);
            this.c1InputPanel1.Items.Add(this.chkKeepRatio);
            this.c1InputPanel1.Items.Add(this.inputLabelPixel);
            this.c1InputPanel1.Items.Add(this.inputSeparator1);
            this.c1InputPanel1.Items.Add(this.inputLabelWidth);
            this.c1InputPanel1.Items.Add(this.tbWidth);
            this.c1InputPanel1.Items.Add(this.inputLabelWidthPixel);
            this.c1InputPanel1.Items.Add(this.inputLabelHeight);
            this.c1InputPanel1.Items.Add(this.tbHeight);
            this.c1InputPanel1.Items.Add(this.inputLabelHeightPixel);
            this.c1InputPanel1.Location = new System.Drawing.Point(0, 0);
            this.c1InputPanel1.Name = "c1InputPanel1";
            this.c1InputPanel1.Size = new System.Drawing.Size(309, 267);
            this.c1InputPanel1.TabIndex = 3;
            // 
            // rbPercent
            // 
            this.rbPercent.Break = C1.Win.C1InputPanel.BreakType.None;
            this.rbPercent.HorizontalAlign = C1.Win.C1InputPanel.InputContentAlignment.Far;
            this.rbPercent.Name = "rbPercent";
            this.rbPercent.Padding = new System.Windows.Forms.Padding(2, 20, 2, 2);
            this.rbPercent.Text = "백분율";
            this.rbPercent.Width = 90;
            // 
            // tbPercent
            // 
            this.tbPercent.Break = C1.Win.C1InputPanel.BreakType.None;
            this.tbPercent.Maximum = new decimal(new int[] {
            999999,
            0,
            0,
            0});
            this.tbPercent.Name = "tbPercent";
            this.tbPercent.Padding = new System.Windows.Forms.Padding(0, 20, 0, 0);
            this.tbPercent.Width = 70;
            // 
            // inputLabelPercentPixel
            // 
            this.inputLabelPercentPixel.Break = C1.Win.C1InputPanel.BreakType.Row;
            this.inputLabelPercentPixel.Name = "inputLabelPercentPixel";
            this.inputLabelPercentPixel.Padding = new System.Windows.Forms.Padding(0, 20, 0, 0);
            this.inputLabelPercentPixel.Text = "픽셀";
            // 
            // rbSize
            // 
            this.rbSize.HorizontalAlign = C1.Win.C1InputPanel.InputContentAlignment.Far;
            this.rbSize.Name = "rbSize";
            this.rbSize.Padding = new System.Windows.Forms.Padding(2, 20, 2, 2);
            this.rbSize.Text = "절대 크기로";
            this.rbSize.Width = 90;
            // 
            // chkKeepRatio
            // 
            this.chkKeepRatio.Name = "chkKeepRatio";
            this.chkKeepRatio.Padding = new System.Windows.Forms.Padding(30, 2, 2, 2);
            this.chkKeepRatio.Text = "가로 세로 비율 유지";
            // 
            // inputLabelPixel
            // 
            this.inputLabelPixel.Name = "inputLabelPixel";
            this.inputLabelPixel.Padding = new System.Windows.Forms.Padding(40, 10, 0, 0);
            this.inputLabelPixel.Text = "픽셀 크기";
            // 
            // inputSeparator1
            // 
            this.inputSeparator1.Height = 17;
            this.inputSeparator1.Name = "inputSeparator1";
            this.inputSeparator1.Padding = new System.Windows.Forms.Padding(0, 10, 0, 0);
            this.inputSeparator1.Width = 150;
            // 
            // inputLabelWidth
            // 
            this.inputLabelWidth.HorizontalAlign = C1.Win.C1InputPanel.InputContentAlignment.Far;
            this.inputLabelWidth.Name = "inputLabelWidth";
            this.inputLabelWidth.Padding = new System.Windows.Forms.Padding(40, 10, 0, 0);
            this.inputLabelWidth.Text = "가로";
            this.inputLabelWidth.Width = 100;
            // 
            // tbWidth
            // 
            this.tbWidth.Break = C1.Win.C1InputPanel.BreakType.None;
            this.tbWidth.Maximum = new decimal(new int[] {
            999999,
            0,
            0,
            0});
            this.tbWidth.Name = "tbWidth";
            this.tbWidth.Padding = new System.Windows.Forms.Padding(0, 10, 0, 0);
            this.tbWidth.Width = 70;
            // 
            // inputLabelWidthPixel
            // 
            this.inputLabelWidthPixel.Break = C1.Win.C1InputPanel.BreakType.Row;
            this.inputLabelWidthPixel.Name = "inputLabelWidthPixel";
            this.inputLabelWidthPixel.Padding = new System.Windows.Forms.Padding(0, 10, 0, 0);
            this.inputLabelWidthPixel.Text = "픽셀";
            // 
            // inputLabelHeight
            // 
            this.inputLabelHeight.HorizontalAlign = C1.Win.C1InputPanel.InputContentAlignment.Far;
            this.inputLabelHeight.Name = "inputLabelHeight";
            this.inputLabelHeight.Padding = new System.Windows.Forms.Padding(40, 3, 0, 0);
            this.inputLabelHeight.Text = "세로";
            this.inputLabelHeight.Width = 100;
            // 
            // tbHeight
            // 
            this.tbHeight.Break = C1.Win.C1InputPanel.BreakType.None;
            this.tbHeight.Maximum = new decimal(new int[] {
            999999,
            0,
            0,
            0});
            this.tbHeight.Name = "tbHeight";
            this.tbHeight.Padding = new System.Windows.Forms.Padding(0, 3, 0, 0);
            this.tbHeight.Width = 70;
            // 
            // inputLabelHeightPixel
            // 
            this.inputLabelHeightPixel.Name = "inputLabelHeightPixel";
            this.inputLabelHeightPixel.Padding = new System.Windows.Forms.Padding(0, 3, 0, 0);
            this.inputLabelHeightPixel.Text = "픽셀";
            // 
            // c1Button2
            // 
            this.c1Button2.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
            this.c1Button2.Location = new System.Drawing.Point(222, 317);
            this.c1Button2.Name = "c1Button2";
            this.c1Button2.Size = new System.Drawing.Size(75, 23);
            this.c1Button2.TabIndex = 1;
            this.c1Button2.Text = "취소";
            this.c1Button2.UseVisualStyleBackColor = true;
            // 
            // c1Button1
            // 
            this.c1Button1.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
            this.c1Button1.Location = new System.Drawing.Point(141, 317);
            this.c1Button1.Name = "c1Button1";
            this.c1Button1.Size = new System.Drawing.Size(75, 23);
            this.c1Button1.TabIndex = 2;
            this.c1Button1.Text = "확인";
            this.c1Button1.UseVisualStyleBackColor = true;
            // 
            // DialogResize
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 12F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(309, 352);
            this.Controls.Add(this.c1SplitContainer1);
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedSingle;
            this.Icon = ((System.Drawing.Icon)(resources.GetObject("$this.Icon")));
            this.KeyPreview = true;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.Name = "DialogResize";
            this.Text = "원본 크기조정";
            ((System.ComponentModel.ISupportInitialize)(this.c1SplitContainer1)).EndInit();
            this.c1SplitContainer1.ResumeLayout(false);
            this.c1SplitterPanel1.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this.c1InputPanel1)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.c1Button2)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.c1Button1)).EndInit();
            this.ResumeLayout(false);

        }

        #endregion

        private C1.Win.C1SplitContainer.C1SplitContainer c1SplitContainer1;
        private C1.Win.C1SplitContainer.C1SplitterPanel c1SplitterPanel1;
        private C1.Win.C1Input.C1Button c1Button2;
        private C1.Win.C1Input.C1Button c1Button1;
        private C1.Win.C1InputPanel.C1InputPanel c1InputPanel1;
        private C1.Win.C1InputPanel.InputRadioButton rbPercent;
        private C1.Win.C1InputPanel.InputNumericBox tbPercent;
        private C1.Win.C1InputPanel.InputLabel inputLabelPercentPixel;
        private C1.Win.C1InputPanel.InputRadioButton rbSize;
        private C1.Win.C1InputPanel.InputCheckBox chkKeepRatio;
        private C1.Win.C1InputPanel.InputLabel inputLabelPixel;
        private C1.Win.C1InputPanel.InputSeparator inputSeparator1;
        private C1.Win.C1InputPanel.InputLabel inputLabelWidth;
        private C1.Win.C1InputPanel.InputNumericBox tbWidth;
        private C1.Win.C1InputPanel.InputLabel inputLabelWidthPixel;
        private C1.Win.C1InputPanel.InputLabel inputLabelHeight;
        private C1.Win.C1InputPanel.InputNumericBox tbHeight;
        private C1.Win.C1InputPanel.InputLabel inputLabelHeightPixel;
    }
}