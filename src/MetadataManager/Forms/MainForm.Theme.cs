using MetadataManager.Resources;
using MetadataManager.Services;
using MetadataManager.UI;

namespace MetadataManager
{
    /// <summary>Aspecto de la ventana y cambio entre el tema claro y el oscuro sin reiniciar.</summary>
    public partial class MainForm
    {
        /// <summary>Lo que se prepara una sola vez; los colores los pone <see cref="ApplyTheme"/>.</summary>
        private void InitializeAppearance()
        {
            var renderer = new FlatRenderer { Primary = buttonClean };
            foreach (var strip in new[] { menuStrip, toolStrip, statusStrip, listContextMenu, gridContextMenu, pictureThumbnail.ContextMenuStrip })
            {
                if (strip is not null) strip.Renderer = renderer;
            }

            listViewFiles.BorderStyle = BorderStyle.None;
            FlatList.Attach(listViewFiles);
            FlatField.Attach(comboRisk);
            RoundedRows.Attach(dataGridViewMetadata);
            FlatScrollBar.Attach(dataGridViewMetadata);
            foreach (var content in new Control[] { listViewFiles, dataGridViewMetadata, pictureThumbnail }) RoundedCorners.Attach(content);
            HandleCreated += (_, _) => ThemeSwitch.StyleTitleBar(this);
        }

        /// <summary>Pone los colores del tema activo.</summary>
        private void ApplyTheme()
        {
            BackColor = Palette.Chrome;
            frameFiles.BackColor = framePreview.BackColor = frameMetadata.BackColor = Palette.Card;

            foreach (var control in new Control[] { listViewFiles, pictureThumbnail, comboRisk, textBoxFilter })
            {
                control.BackColor = Palette.Surface;
                control.ForeColor = Palette.Text;
            }

            // Al cambiar los bordes, la tabla recalcula el reparto de sus columnas.
            float propertyWeight = columnProperty.FillWeight, valueWeight = columnValue.FillWeight;
            Palette.Style(dataGridViewMetadata);
            (columnProperty.FillWeight, columnValue.FillWeight) = (propertyWeight, valueWeight);
            _categoryStyle.BackColor = Palette.CategoryBack;
            _categoryStyle.ForeColor = Palette.CategoryFore;
            _categoryStyle.SelectionBackColor = Palette.SelectionBack;
            _categoryStyle.SelectionForeColor = Palette.SelectionText;
            _editableStyle.BackColor = Palette.EditableCell;

            foreach (var item in _allItems) UpdateRiskCell(item);

            _statusUpdate.LinkColor = Palette.Link;
            _statusCancel.LinkColor = Palette.Link;
            menuTheme.Text = Application.IsDarkModeEnabled ? Strings.ThemeUseLight : Strings.ThemeUseDark;
            menuTheme.ToolTipText = menuTheme.Text;
            ApplyGlyphs();
        }

        private void OnThemeToggleRequested(object? sender, EventArgs e) =>
            SwitchTheme(Application.IsDarkModeEnabled ? AppTheme.Light : AppTheme.Dark);

        private void SwitchTheme(AppTheme theme)
        {
            _settings.Theme = theme;
            Palette.Apply(theme);
            ApplyTheme();
            UpdateExifToolStatus();
            ThemeSwitch.Refresh(this);
        }
    }
}
