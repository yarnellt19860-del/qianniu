using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace QianniuFoodHelper
{
    public class PhraseEditDialog : Form
    {
        private ComboBox cmbCategory;
        private TextBox txtTitle;
        private TextBox txtKeywords;
        private TextBox txtContent;
        private Label lblCharCount;
        private Button btnSave;
        private Button btnCancel;

        public PhraseItem ResultItem { get; private set; }
        private readonly string editingId;
        private readonly int editingUseCount;

        public PhraseEditDialog(PhraseItem existing, List<string> existingCategories)
        {
            editingId = existing != null ? existing.Id : Guid.NewGuid().ToString("N");
            editingUseCount = existing != null ? existing.UseCount : 0;

            Text = existing == null ? "新增快捷话术" : "编辑快捷话术";
            Size = new Size(480, 470);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Color.White;
            Font = new Font("Microsoft YaHei UI", 9.5f);

            int pad = 18;
            int labelW = 90;
            int inputX = pad + labelW;
            int inputW = ClientSize.Width - inputX - pad;

            Label lblCat = new Label
            {
                Text = "话术分类：",
                Location = new Point(pad, 20),
                Size = new Size(labelW, 24),
                TextAlign = ContentAlignment.MiddleLeft
            };

            cmbCategory = new ComboBox
            {
                Location = new Point(inputX, 18),
                Size = new Size(inputW, 28),
                DropDownStyle = ComboBoxStyle.DropDown
            };
            if (existingCategories != null)
            {
                foreach (string c in existingCategories)
                {
                    if (!string.IsNullOrWhiteSpace(c) && !cmbCategory.Items.Contains(c))
                    {
                        cmbCategory.Items.Add(c);
                    }
                }
            }
            if (cmbCategory.Items.Count == 0)
            {
                cmbCategory.Items.Add("常用礼貌语");
            }

            Label lblTitle = new Label
            {
                Text = "话术标题：",
                Location = new Point(pad, 60),
                Size = new Size(labelW, 24),
                TextAlign = ContentAlignment.MiddleLeft
            };

            txtTitle = new TextBox
            {
                Location = new Point(inputX, 58),
                Size = new Size(inputW, 28)
            };

            Label lblKw = new Label
            {
                Text = "触发关键词：",
                Location = new Point(pad, 100),
                Size = new Size(labelW, 24),
                TextAlign = ContentAlignment.MiddleLeft
            };

            txtKeywords = new TextBox
            {
                Location = new Point(inputX, 98),
                Size = new Size(inputW, 28)
            };

            Label lblKwHint = new Label
            {
                Text = "多个词用空格隔开（例：保质期 过期 日期），复制买家消息命中即推荐",
                Location = new Point(inputX, 130),
                Size = new Size(inputW, 20),
                ForeColor = Color.FromArgb(115, 125, 140),
                Font = new Font("Microsoft YaHei UI", 8.2f)
            };

            Label lblContent = new Label
            {
                Text = "回复内容：",
                Location = new Point(pad, 160),
                Size = new Size(labelW, 24),
                TextAlign = ContentAlignment.MiddleLeft
            };

            txtContent = new TextBox
            {
                Location = new Point(pad, 188),
                Size = new Size(ClientSize.Width - pad * 2, 168),
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                AcceptsReturn = true
            };
            txtContent.TextChanged += delegate
            {
                lblCharCount.Text = string.Format("当前 {0} 字", txtContent.Text.Length);
            };

            lblCharCount = new Label
            {
                Text = "当前 0 字",
                Location = new Point(pad, 362),
                Size = new Size(160, 22),
                ForeColor = Color.FromArgb(115, 125, 140),
                Font = new Font("Microsoft YaHei UI", 8.5f)
            };

            btnSave = new Button
            {
                Text = "保存话术",
                Location = new Point(ClientSize.Width - pad - 186, 376),
                Size = new Size(88, 34),
                BackColor = Color.FromArgb(22, 119, 255),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += BtnSave_Click;

            btnCancel = new Button
            {
                Text = "取消",
                Location = new Point(ClientSize.Width - pad - 88, 376),
                Size = new Size(88, 34),
                BackColor = Color.FromArgb(240, 242, 245),
                ForeColor = Color.FromArgb(60, 68, 80),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnCancel.FlatAppearance.BorderSize = 0;
            btnCancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };

            Controls.Add(lblCat);
            Controls.Add(cmbCategory);
            Controls.Add(lblTitle);
            Controls.Add(txtTitle);
            Controls.Add(lblKw);
            Controls.Add(txtKeywords);
            Controls.Add(lblKwHint);
            Controls.Add(lblContent);
            Controls.Add(txtContent);
            Controls.Add(lblCharCount);
            Controls.Add(btnSave);
            Controls.Add(btnCancel);

            if (existing != null)
            {
                cmbCategory.Text = existing.Category;
                txtTitle.Text = existing.Title;
                txtKeywords.Text = existing.Keywords;
                txtContent.Text = existing.Content;
            }
            else
            {
                cmbCategory.SelectedIndex = 0;
            }
        }

        private void BtnSave_Click(object sender, EventArgs e)
        {
            string cat = cmbCategory.Text.Trim();
            string title = txtTitle.Text.Trim();
            string keywords = txtKeywords.Text.Trim();
            string content = txtContent.Text.Trim();

            if (string.IsNullOrEmpty(cat))
            {
                cat = "常用礼貌语";
            }
            if (string.IsNullOrEmpty(content))
            {
                MessageBox.Show("请填写回复内容！", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtContent.Focus();
                return;
            }
            if (string.IsNullOrEmpty(title))
            {
                title = content.Length > 12 ? content.Substring(0, 12) + "..." : content;
            }

            ResultItem = new PhraseItem
            {
                Id = editingId,
                Category = cat,
                Title = title,
                Keywords = keywords,
                Content = content,
                UseCount = editingUseCount
            };

            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
