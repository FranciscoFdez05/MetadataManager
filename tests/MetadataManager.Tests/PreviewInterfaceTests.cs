using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.ExceptionServices;
using System.Windows.Forms;
using MetadataManager.Services;
using Xunit;

namespace MetadataManager.Tests;

/// <summary>Ventanas reales, fuera de la pantalla, con su propio bucle de mensajes.</summary>
public class PreviewInterfaceTests
{
    [Fact]
    public void The_preview_can_be_rotated_from_its_menu()
    {
        using var workspace = new TempWorkspace();
        string path = CreateLandscape(workspace, "a.png");

        RunInterface(() =>
        {
            using var form = OpenMainForm(path);
            var picture = Find<PictureBox>(form, "pictureThumbnail");
            WaitUntil(() => picture.Image is not null);
            Assert.Equal(new Size(480, 240), picture.Image!.Size);

            // Ampliar, separador, izquierda, derecha.
            picture.ContextMenuStrip!.Items[3].PerformClick();
            Assert.Equal(new Size(240, 480), picture.Image.Size);

            picture.ContextMenuStrip.Items[2].PerformClick();
            Assert.Equal(new Size(480, 240), picture.Image.Size);
        });
    }

    [Fact]
    public void Selecting_many_files_ends_with_one_loaded()
    {
        using var workspace = new TempWorkspace();
        string[] paths = Enumerable.Range(0, 30).Select(index => CreateLandscape(workspace, $"{index:00}.png")).ToArray();

        RunInterface(() =>
        {
            using var form = OpenMainForm(paths);
            var list = Find<ListView>(form, "listViewFiles");
            var grid = Find<DataGridView>(form, "dataGridViewMetadata");
            WaitUntil(() => list.Items.Count == paths.Length && grid.Rows.Count > 0);

            Press(list, Keys.Control | Keys.A);
            WaitUntil(() => grid.Rows.Cast<DataGridViewRow>().Any(row => Equals(row.Cells[1].Value, "00.png")));

            Assert.Equal(paths.Length, list.SelectedItems.Count);
        });
    }

    [Fact]
    public void F5_reads_the_file_again()
    {
        using var workspace = new TempWorkspace();
        string path = workspace.CreateText("nota.txt", "a");

        RunInterface(() =>
        {
            using var form = OpenMainForm(path);
            var list = Find<ListView>(form, "listViewFiles");
            WaitUntil(() => list.Items.Count == 1 && list.SelectedItems.Count == 1);
            Assert.StartsWith("1 ", list.Items[0].SubItems[2].Text);

            File.WriteAllText(path, "contenido");
            var menu = form.MainMenuStrip!.Items.Cast<ToolStripMenuItem>().SelectMany(item => item.DropDownItems.OfType<ToolStripMenuItem>());
            var reload = menu.Single(item => item.ShortcutKeys == Keys.F5);
            WaitUntil(() => reload.Enabled);
            reload.PerformClick();

            Assert.StartsWith("9 ", list.Items[0].SubItems[2].Text);
        });
    }

    [Fact]
    public void The_rename_dialog_shows_the_plan_it_will_apply()
    {
        using var workspace = new TempWorkspace();
        string path = workspace.CreateText("nota.txt", "a");

        RunInterface(() =>
        {
            using var dialog = new RenameForm(BatchRenamer.Read(new[] { path }), "{nombre}-{n}");
            ShowOffScreen(dialog);
            var list = Find<ListView>(dialog, "listViewPlan");
            Assert.Equal("nota-001.txt", list.Items[0].SubItems[1].Text);

            // Sin cambios no hay nada que aceptar.
            Find<TextBox>(dialog, "textBoxPattern").Text = "{nombre}";
            Assert.False(Find<Button>(dialog, "buttonRename").Enabled);
            WaitUntil(() => list.Items[0].SubItems[1].Text == "nota.txt");
            Assert.False(Find<Button>(dialog, "buttonRename").Enabled);
        });
    }

    [Fact]
    public void The_risk_column_is_filled_and_filters_the_list()
    {
        using var workspace = new TempWorkspace();
        string risky = workspace.CreateJpegWithExif("autor.jpg", (0x013B, "Ana"));
        string harmless = CreateLandscape(workspace, "limpia.png");

        RunInterface(() =>
        {
            using var form = OpenMainForm(risky, harmless);
            var list = Find<ListView>(form, "listViewFiles");
            WaitUntil(() => list.Items.Count == 2 && list.Items.Cast<ListViewItem>().All(item => item.SubItems[3].Text is not ("…" or "")));
            Assert.Equal(new[] { "Medio", "Ninguno" }, list.Items.Cast<ListViewItem>().Select(item => item.SubItems[3].Text));

            var filter = Find<ComboBox>(form, "comboRisk");
            filter.SelectedIndex = 2;
            Assert.Equal("autor.jpg", Assert.Single(list.Items.Cast<ListViewItem>()).Text);

            filter.SelectedIndex = 0;
            Assert.Equal(2, list.Items.Count);
        });
    }

    [Fact]
    public void Opening_a_drop_down_shows_every_option_and_keeps_the_value()
    {
        RunInterface(() =>
        {
            using var dialog = new OptionsForm(new AppSettings());
            ShowOffScreen(dialog);
            var theme = Find<ComboBox>(dialog, "comboTheme");
            int chosen = theme.SelectedIndex;

            theme.DroppedDown = true;
            Assert.True(theme.DroppedDown);
            Assert.True(theme.DropDownHeight > theme.Items.Count * theme.ItemHeight);

            theme.DroppedDown = false;
            Assert.Equal(chosen, theme.SelectedIndex);
        });
    }

    [Fact]
    public void Dialogs_only_accept_meaningful_values()
    {
        RunInterface(() =>
        {
            using var selective = new SelectiveCleanForm();
            ShowOffScreen(selective);
            Assert.Equal(new[] { PrivacyKind.Location, PrivacyKind.SerialNumber }, selective.Kinds.Order());
            Find<CheckBox>(selective, "checkLocation").Checked = false;
            Find<CheckBox>(selective, "checkSerialNumber").Checked = false;
            Assert.False(Find<Button>(selective, "buttonClean").Enabled);

            using var edit = new BatchEditForm(2);
            ShowOffScreen(edit);
            Assert.False(Find<Button>(edit, "buttonApply").Enabled);
            Find<TextBox>(edit, "textXMP:Creator").Text = "Ana";
            Assert.Equal(KeyValuePair.Create("XMP:Creator", "Ana"), Assert.Single(edit.Values));
            Assert.True(Find<Button>(edit, "buttonApply").Enabled);

            using var shift = new ShiftDatesForm(2, new DateTime(2024, 1, 1, 1, 0, 0));
            ShowOffScreen(shift);
            Assert.False(Find<Button>(shift, "buttonApply").Enabled);
            Find<NumericUpDown>(shift, "numberHours").Value = 2;
            Find<RadioButton>(shift, "radioBackward").Checked = true;
            Assert.Equal(TimeSpan.FromHours(-2), shift.Shift);
            Assert.EndsWith("2023-12-31 23:00:00", Find<Label>(shift, "labelExample").Text);
        });
    }

    [Fact]
    public void The_result_window_shows_what_was_removed()
    {
        var result = new CleanResult(@"C:\a.jpg", @"C:\a.jpg", null, CleanScope.Complete, "ok")
        {
            Changes = new[] { new MetadataChange("Exif IFD0 - Artist", "Ana", null) }
        };

        RunInterface(() =>
        {
            using var window = new CleanResultForm(new[] { result });
            ShowOffScreen(window);
            var row = Assert.Single(Find<ListView>(window, "listViewChanges").Items.Cast<ListViewItem>());
            Assert.Equal(new[] { "Exif IFD0 - Artist", "Ana", "—" }, row.SubItems.Cast<ListViewItem.ListViewSubItem>().Select(cell => cell.Text));
        });
    }

    [Fact]
    public void The_enlarged_window_loads_a_larger_image_with_the_same_rotation()
    {
        using var workspace = new TempWorkspace();
        string path = CreateLandscape(workspace, "a.png");

        RunInterface(() =>
        {
            using var window = new PreviewForm(path, new Bitmap(24, 48), RotateFlipType.Rotate90FlipNone, allowExecutable: false);
            ShowOffScreen(window);
            var picture = window.Controls.OfType<PictureBox>().Single();

            WaitUntil(() => picture.Image!.Width > 24);
            Assert.Equal(new Size(500, 1000), picture.Image!.Size);
        });
    }

    [Fact]
    public void The_licenses_window_includes_every_bundled_component()
    {
        RunInterface(() =>
        {
            using var window = new LicensesForm();
            ShowOffScreen(window);
            string text = Find<TextBox>(window, "textLicenses").Text;

            foreach (string component in new[] { "MIT License", "MetadataExtractor", "XmpCore", "PDFsharp", ".NET Runtime" })
            {
                Assert.Contains(component, text);
            }
        });
    }

    [Fact]
    public void Profiles_are_saved_loaded_and_deleted_in_the_dialog()
    {
        RunInterface(() =>
        {
            using var dialog = new SelectiveCleanForm(CleanProfile.Defaults);
            ShowOffScreen(dialog);
            var name = Find<ComboBox>(dialog, "comboProfile");
            var save = Find<Button>(dialog, "buttonSaveProfile");
            Assert.False(save.Enabled);

            name.SelectedIndex = 1;
            Assert.True(dialog.Kinds.SetEquals(CleanProfile.Defaults[1].Kinds));
            Assert.False(save.Enabled);   // ya está guardado así

            name.Text = "Mío";
            Find<CheckBox>(dialog, "checkDate").Checked = true;
            save.PerformClick();
            Assert.True(dialog.ProfilesChanged);
            Assert.Contains(PrivacyKind.Date, dialog.Profiles.Single(profile => profile.Name == "Mío").Kinds);
            Assert.Equal("Mío", name.Text);

            Find<Button>(dialog, "buttonDeleteProfile").PerformClick();
            Assert.Equal(2, dialog.Profiles.Count);
        });
    }

    [Fact]
    public void A_new_version_is_announced_only_if_the_user_asked_for_it()
    {
        RunInterface(() =>
        {
            foreach (bool enabled in new[] { false, true })
            {
                int calls = 0;
                using var form = new MainForm(new AppSettings { UseExifTool = false, CheckUpdates = enabled }, Array.Empty<string>())
                {
                    LatestVersionSource = _ => { calls++; return Task.FromResult<Version?>(new Version(99, 0, 0)); }
                };
                ShowOffScreen(form);
                Application.DoEvents();

                var notice = form.Controls.OfType<StatusStrip>().Single().Items["statusUpdate"]!;
                Assert.Equal(enabled ? 1 : 0, calls);
                Assert.Equal(enabled, notice.Available);
                if (enabled) Assert.EndsWith(" 99.0.0", notice.Text);
            }
        });
    }

    [Fact]
    public void The_window_closes_once_the_update_is_downloaded()
    {
        RunInterface(() =>
        {
            foreach (bool cancel in new[] { true, false })
            {
                var update = new PendingUpdate(UpdateKind.Portable, "nuevo.exe", "viejo.exe");
                using var form = new MainForm(new AppSettings { UseExifTool = false }, Array.Empty<string>())
                {
                    DownloadSource = (_, _, _, _) => cancel
                        ? Task.FromException<PendingUpdate>(new OperationCanceledException())
                        : Task.FromResult(update)
                };
                ShowOffScreen(form);

                var install = form.InstallUpdateAsync(new Version(99, 0, 0), UpdateKind.Portable);
                WaitUntil(() => install.IsCompleted);

                Assert.Equal(cancel, form.Visible);
                Assert.Equal(cancel ? null : update, form.PendingUpdate);
            }
        });
    }

    [Fact]
    public void Categories_can_be_collapsed_with_the_keyboard()
    {
        using var workspace = new TempWorkspace();
        string path = workspace.CreateText("nota.txt", "a");

        RunInterface(() =>
        {
            using var form = OpenMainForm(path);
            var grid = Find<DataGridView>(form, "dataGridViewMetadata");
            WaitUntil(() => grid.Rows.Cast<DataGridViewRow>().Any(row => Equals(row.Cells[1].Value, "nota.txt")));
            int rows = grid.Rows.Count;

            grid.CurrentCell = grid.Rows[0].Cells[0];
            Assert.EndsWith("expandida", grid.Rows[0].Cells[0].AccessibilityObject.Name);
            Press(grid, Keys.Left);
            Assert.True(grid.Rows.Count < rows);
            Assert.Equal(0, grid.CurrentCell!.RowIndex);
            Assert.EndsWith("contraída", grid.Rows[0].Cells[0].AccessibilityObject.Name);

            Press(grid, Keys.Enter);
            Assert.Equal(rows, grid.Rows.Count);
        });
    }

    [Fact]
    public void The_metadata_table_scrolls_with_its_own_bar()
    {
        using var workspace = new TempWorkspace();
        string path = workspace.CreateText("nota.txt", "a");

        RunInterface(() =>
        {
            using var form = OpenMainForm(path);
            var grid = Find<DataGridView>(form, "dataGridViewMetadata");
            WaitUntil(() => grid.Rows.Cast<DataGridViewRow>().Any(row => Equals(row.Cells[1].Value, "nota.txt")));
            for (int i = 0; i < 100; i++) grid.Rows.Add("x", "y");
            Application.DoEvents();

            var bar = Assert.Single(grid.Parent!.Controls.OfType<UI.FlatScrollBar>());
            Assert.True(bar.Visible);

            // Arrastrar el tirador hasta abajo, volver arriba y pulsar el carril.
            int top = grid.ColumnHeadersHeight + 10;
            Mouse(bar, "OnMouseDown", top);
            Mouse(bar, "OnMouseMove", bar.Height * 2);
            Assert.True(grid.Rows[^1].Displayed);
            Mouse(bar, "OnMouseMove", 0);
            Assert.Equal(0, grid.FirstDisplayedScrollingRowIndex);
            Mouse(bar, "OnMouseUp", 0);
            Mouse(bar, "OnMouseDown", bar.Height - 10);
            Assert.True(grid.FirstDisplayedScrollingRowIndex > 0);
        });

        static void Mouse(Control control, string method, int y) =>
            typeof(Control).GetMethod(method, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                .Invoke(control, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 5, y, 0) });
    }

    [Fact]
    public void The_theme_changes_without_losing_the_loaded_files()
    {
        using var workspace = new TempWorkspace();
        string[] paths = { workspace.CreateText("a.txt", "a"), workspace.CreateText("b.txt", "b") };

        RunInterface(() =>
        {
            bool dark = Application.IsDarkModeEnabled;

            try
            {
                using var form = OpenMainForm(paths);
                var list = Find<ListView>(form, "listViewFiles");
                var grid = Find<DataGridView>(form, "dataGridViewMetadata");
                WaitUntil(() => list.Items.Count == 2 && grid.Rows.Count > 0);
                int rows = grid.Rows.Count;
                Color before = list.BackColor;

                var toggle = form.MainMenuStrip!.Items["menuTheme"]!;
                toggle.PerformClick();
                Application.DoEvents();

                Assert.Equal(!dark, Application.IsDarkModeEnabled);
                Assert.NotEqual(before, list.BackColor);
                Assert.Equal(2, list.Items.Count);
                Assert.Equal("a.txt", Assert.Single(list.SelectedItems.Cast<ListViewItem>()).Text);
                Assert.Equal(rows, grid.Rows.Count);

                toggle.PerformClick();
                Assert.Equal(dark, Application.IsDarkModeEnabled);
                Assert.Equal(before, list.BackColor);
            }
            finally
            {
                Application.SetColorMode(SystemColorMode.Classic);
            }
        });
    }

    [Fact]
    public void Every_control_has_a_name_for_screen_readers()
    {
        using var workspace = new TempWorkspace();
        string path = workspace.CreateText("nota.txt", "a");
        var result = new CleanResult(path, path, null, CleanScope.Complete, "ok");

        RunInterface(() =>
        {
            var forms = new Form[]
            {
                new MainForm(new AppSettings { UseExifTool = false }, Array.Empty<string>()), new OptionsForm(new AppSettings()),
                new SelectiveCleanForm(), new BatchEditForm(1), new ShiftDatesForm(1, new DateTime(2024, 1, 1)),
                new RenameForm(BatchRenamer.Read(new[] { path }), "{nombre}"), new CleanResultForm(new[] { result }), new LicensesForm()
            };

            foreach (var form in forms)
            {
                using (form)
                {
                    ShowOffScreen(form);

                    foreach (var control in Descendants(form).Where(control => control is ListView or DataGridView or TextBoxBase or ComboBox or NumericUpDown or ButtonBase or PictureBox))
                    {
                        // Las piezas internas de un campo numérico o de la barra heredan el nombre de su dueño.
                        if (control.Parent is NumericUpDown) continue;
                        string? name = control.Parent is ToolStrip strip
                            ? strip.Items.OfType<ToolStripControlHost>().Single(host => host.Control == control).AccessibilityObject.Name
                            : control.AccessibilityObject.Name;
                        Assert.False(string.IsNullOrWhiteSpace(name), $"{form.GetType().Name}: {control.GetType().Name} «{control.Name}» sin nombre accesible");
                    }
                }
            }
        });
    }

    private static IEnumerable<Control> Descendants(Control parent) =>
        parent.Controls.Cast<Control>().SelectMany(child => Descendants(child).Prepend(child));

    private static string CreateLandscape(TempWorkspace workspace, string name)
    {
        string path = workspace.Combine(name);
        using var bitmap = new Bitmap(1000, 500);
        bitmap.Save(path, ImageFormat.Png);
        return path;
    }

    private static MainForm OpenMainForm(params string[] paths)
    {
        var form = new MainForm(new AppSettings { UseExifTool = false }, paths);
        ShowOffScreen(form);
        return form;
    }

    private static void ShowOffScreen(Form form)
    {
        form.StartPosition = FormStartPosition.Manual;
        form.Location = new Point(-20000, -20000);
        form.ShowInTaskbar = false;
        form.Show();
    }

    private static T Find<T>(Form form, string name) where T : Control =>
        Assert.IsType<T>(Assert.Single(form.Controls.Find(name, searchAllChildren: true)));

    /// <summary>Entrega la tecla al control como lo haría Windows, sin depender del foco.</summary>
    private static void Press(Control control, Keys keys) =>
        typeof(Control).GetMethod("OnKeyDown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(control, new object[] { new KeyEventArgs(keys) });

    private static void WaitUntil(Func<bool> condition)
    {
        var limit = DateTime.UtcNow.AddSeconds(20);

        while (!condition())
        {
            Assert.True(DateTime.UtcNow < limit, "La interfaz no llegó al estado esperado.");
            Application.DoEvents();
            Thread.Sleep(5);
        }
    }

    /// <summary>Windows Forms exige un hilo STA; los de xUnit son MTA.</summary>
    private static void RunInterface(Action action)
    {
        ExceptionDispatchInfo? failure = null;

        var thread = new Thread(() =>
        {
            try
            {
                // Un error dentro del bucle de mensajes debe fallar la prueba, no abrir un diálogo que nadie cierra.
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException, threadScope: true);

                // DoEvents retira el contexto de sincronización al terminar: sin fijarlo, lo que sigue a
                // un await tocaría la ventana desde otro hilo y la prueba podía quedarse bloqueada.
                WindowsFormsSynchronizationContext.AutoInstall = false;
                SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());

                action();
            }
            catch (Exception ex)
            {
                failure = ExceptionDispatchInfo.Capture(ex);
            }
        });

        thread.IsBackground = true;
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(90)), "La ventana se quedó bloqueada.");
        failure?.Throw();
    }
}
