namespace MetadataManager
{
    partial class OptionsForm
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && components != null) components.Dispose();
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            groupClean = new GroupBox();
            labelOutputMode = new Label();
            radioOverwrite = new RadioButton();
            radioBackup = new RadioButton();
            radioCopy = new RadioButton();
            labelDate = new Label();
            textBoxDate = new TextBox();
            checkPreserveOrientation = new CheckBox();
            checkResetDates = new CheckBox();
            checkUseExifTool = new CheckBox();
            groupInterface = new GroupBox();
            labelLanguage = new Label();
            comboLanguage = new ComboBox();
            labelTheme = new Label();
            comboTheme = new ComboBox();
            checkUpdates = new CheckBox();
            checkShowThumbnail = new CheckBox();
            checkExplorerMenu = new CheckBox();
            labelRestart = new Label();
            buttonAccept = new Button();
            buttonCancel = new Button();
            groupClean.SuspendLayout();
            groupInterface.SuspendLayout();
            SuspendLayout();
            //
            // groupClean
            //
            groupClean.Controls.Add(labelOutputMode);
            groupClean.Controls.Add(radioOverwrite);
            groupClean.Controls.Add(radioBackup);
            groupClean.Controls.Add(radioCopy);
            groupClean.Controls.Add(labelDate);
            groupClean.Controls.Add(textBoxDate);
            groupClean.Controls.Add(checkPreserveOrientation);
            groupClean.Controls.Add(checkResetDates);
            groupClean.Controls.Add(checkUseExifTool);
            groupClean.Location = new Point(12, 12);
            groupClean.Name = "groupClean";
            groupClean.Size = new Size(456, 260);
            groupClean.TabIndex = 0;
            groupClean.TabStop = false;
            groupClean.Text = "Limpieza";
            //
            // labelOutputMode
            //
            labelOutputMode.AutoSize = true;
            labelOutputMode.Location = new Point(16, 38);
            labelOutputMode.Name = "labelOutputMode";
            labelOutputMode.Size = new Size(120, 15);
            labelOutputMode.TabIndex = 0;
            labelOutputMode.Text = "Archivos originales:";
            //
            // radioOverwrite
            //
            radioOverwrite.AutoSize = true;
            radioOverwrite.Location = new Point(28, 60);
            radioOverwrite.Name = "radioOverwrite";
            radioOverwrite.Size = new Size(160, 19);
            radioOverwrite.TabIndex = 1;
            radioOverwrite.Text = "Sobrescribir el original";
            radioOverwrite.UseVisualStyleBackColor = true;
            //
            // radioBackup
            //
            radioBackup.AutoSize = true;
            radioBackup.Location = new Point(28, 84);
            radioBackup.Name = "radioBackup";
            radioBackup.Size = new Size(200, 19);
            radioBackup.TabIndex = 2;
            radioBackup.Text = "Crear copia de seguridad .bak";
            radioBackup.UseVisualStyleBackColor = true;
            //
            // radioCopy
            //
            radioCopy.AutoSize = true;
            radioCopy.Location = new Point(28, 108);
            radioCopy.Name = "radioCopy";
            radioCopy.Size = new Size(280, 19);
            radioCopy.TabIndex = 3;
            radioCopy.Text = "Dejar el original y crear una copia limpia";
            radioCopy.UseVisualStyleBackColor = true;
            //
            // labelDate
            //
            labelDate.AutoSize = true;
            labelDate.Location = new Point(16, 144);
            labelDate.Name = "labelDate";
            labelDate.Size = new Size(140, 15);
            labelDate.TabIndex = 4;
            labelDate.Text = "Fecha de normalización:";
            //
            // textBoxDate
            //
            textBoxDate.Location = new Point(180, 141);
            textBoxDate.Name = "textBoxDate";
            textBoxDate.Size = new Size(180, 23);
            textBoxDate.TabIndex = 5;
            //
            // checkPreserveOrientation
            //
            checkPreserveOrientation.AutoSize = true;
            checkPreserveOrientation.Location = new Point(19, 176);
            checkPreserveOrientation.Name = "checkPreserveOrientation";
            checkPreserveOrientation.Size = new Size(260, 19);
            checkPreserveOrientation.TabIndex = 6;
            checkPreserveOrientation.Text = "Conservar la orientación de las imágenes";
            checkPreserveOrientation.UseVisualStyleBackColor = true;
            //
            // checkResetDates
            //
            checkResetDates.AutoSize = true;
            checkResetDates.Location = new Point(19, 200);
            checkResetDates.Name = "checkResetDates";
            checkResetDates.Size = new Size(320, 19);
            checkResetDates.TabIndex = 7;
            checkResetDates.Text = "Normalizar también las fechas del sistema de archivos";
            checkResetDates.UseVisualStyleBackColor = true;
            //
            // checkUseExifTool
            //
            checkUseExifTool.AutoSize = true;
            checkUseExifTool.Location = new Point(19, 224);
            checkUseExifTool.Name = "checkUseExifTool";
            checkUseExifTool.Size = new Size(250, 19);
            checkUseExifTool.TabIndex = 8;
            checkUseExifTool.Text = "Usar ExifTool cuando esté disponible";
            checkUseExifTool.UseVisualStyleBackColor = true;
            //
            // groupInterface
            //
            groupInterface.Controls.Add(labelLanguage);
            groupInterface.Controls.Add(comboLanguage);
            groupInterface.Controls.Add(labelTheme);
            groupInterface.Controls.Add(comboTheme);
            groupInterface.Controls.Add(checkShowThumbnail);
            groupInterface.Controls.Add(checkExplorerMenu);
            groupInterface.Controls.Add(checkUpdates);
            groupInterface.Controls.Add(labelRestart);
            groupInterface.Location = new Point(12, 282);
            groupInterface.Name = "groupInterface";
            groupInterface.Size = new Size(456, 214);
            groupInterface.TabIndex = 1;
            groupInterface.TabStop = false;
            groupInterface.Text = "Interfaz";
            //
            // labelLanguage
            //
            labelLanguage.AutoSize = true;
            labelLanguage.Location = new Point(16, 41);
            labelLanguage.Name = "labelLanguage";
            labelLanguage.Size = new Size(48, 15);
            labelLanguage.TabIndex = 0;
            labelLanguage.Text = "Idioma:";
            //
            // comboLanguage
            //
            comboLanguage.DropDownStyle = ComboBoxStyle.DropDownList;
            comboLanguage.Location = new Point(180, 38);
            comboLanguage.Name = "comboLanguage";
            comboLanguage.Size = new Size(250, 23);
            comboLanguage.TabIndex = 1;
            //
            // labelTheme
            //
            labelTheme.AutoSize = true;
            labelTheme.Location = new Point(16, 74);
            labelTheme.Name = "labelTheme";
            labelTheme.Size = new Size(40, 15);
            labelTheme.TabIndex = 2;
            labelTheme.Text = "Tema:";
            //
            // comboTheme
            //
            comboTheme.DropDownStyle = ComboBoxStyle.DropDownList;
            comboTheme.Location = new Point(180, 71);
            comboTheme.Name = "comboTheme";
            comboTheme.Size = new Size(250, 23);
            comboTheme.TabIndex = 3;
            //
            // checkUpdates
            //
            checkUpdates.AutoSize = true;
            checkUpdates.Location = new Point(19, 154);
            checkUpdates.Name = "checkUpdates";
            checkUpdates.Size = new Size(320, 19);
            checkUpdates.TabIndex = 6;
            checkUpdates.Text = "Avisar de versiones nuevas";
            checkUpdates.UseVisualStyleBackColor = true;
            //
            // checkShowThumbnail
            //
            checkShowThumbnail.AutoSize = true;
            checkShowThumbnail.Location = new Point(19, 106);
            checkShowThumbnail.Name = "checkShowThumbnail";
            checkShowThumbnail.Size = new Size(240, 19);
            checkShowThumbnail.TabIndex = 4;
            checkShowThumbnail.Text = "Mostrar la vista previa de la imagen";
            checkShowThumbnail.UseVisualStyleBackColor = true;
            //
            // checkExplorerMenu
            //
            checkExplorerMenu.AutoSize = true;
            checkExplorerMenu.Location = new Point(19, 130);
            checkExplorerMenu.Name = "checkExplorerMenu";
            checkExplorerMenu.Size = new Size(320, 19);
            checkExplorerMenu.TabIndex = 5;
            checkExplorerMenu.Text = "Añadir «Limpiar metadatos» al menú del Explorador";
            checkExplorerMenu.UseVisualStyleBackColor = true;
            //
            // labelRestart
            //
            labelRestart.AutoSize = true;
            labelRestart.ForeColor = SystemColors.GrayText;
            labelRestart.Location = new Point(16, 184);
            labelRestart.Name = "labelRestart";
            labelRestart.Size = new Size(380, 15);
            labelRestart.TabIndex = 7;
            labelRestart.Text = "El cambio de idioma se aplicará al reiniciar la aplicación.";
            //
            // buttonAccept
            //
            buttonAccept.DialogResult = DialogResult.OK;
            buttonAccept.Location = new Point(292, 508);
            buttonAccept.Name = "buttonAccept";
            buttonAccept.Size = new Size(85, 28);
            buttonAccept.TabIndex = 2;
            buttonAccept.Text = "Aceptar";
            buttonAccept.UseVisualStyleBackColor = true;
            buttonAccept.Click += OnAcceptClicked;
            //
            // buttonCancel
            //
            buttonCancel.DialogResult = DialogResult.Cancel;
            buttonCancel.Location = new Point(383, 508);
            buttonCancel.Name = "buttonCancel";
            buttonCancel.Size = new Size(85, 28);
            buttonCancel.TabIndex = 3;
            buttonCancel.Text = "Cancelar";
            buttonCancel.UseVisualStyleBackColor = true;
            //
            // OptionsForm
            //
            AcceptButton = buttonAccept;
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            CancelButton = buttonCancel;
            ClientSize = new Size(480, 548);
            Controls.Add(buttonCancel);
            Controls.Add(buttonAccept);
            Controls.Add(groupInterface);
            Controls.Add(groupClean);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Name = "OptionsForm";
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = "Opciones";
            groupClean.ResumeLayout(false);
            groupClean.PerformLayout();
            groupInterface.ResumeLayout(false);
            groupInterface.PerformLayout();
            ResumeLayout(false);
        }

        #endregion

        private GroupBox groupClean;
        private Label labelOutputMode;
        private RadioButton radioOverwrite;
        private RadioButton radioBackup;
        private RadioButton radioCopy;
        private Label labelDate;
        private TextBox textBoxDate;
        private CheckBox checkPreserveOrientation;
        private CheckBox checkResetDates;
        private CheckBox checkUseExifTool;
        private GroupBox groupInterface;
        private Label labelLanguage;
        private ComboBox comboLanguage;
        private Label labelTheme;
        private ComboBox comboTheme;
        private CheckBox checkUpdates;
        private CheckBox checkShowThumbnail;
        private CheckBox checkExplorerMenu;
        private Label labelRestart;
        private Button buttonAccept;
        private Button buttonCancel;
    }
}
