using System.Globalization;
using MetadataManager.Models;
using MetadataManager.Resources;
using MetadataManager.Services;
using MetadataManager.UI;

namespace MetadataManager
{
    /// <summary>Columna de riesgo de la lista, su cálculo en segundo plano y el filtro.</summary>
    public partial class MainForm
    {
        /// <summary>Archivos que se analizan entre dos actualizaciones de la lista.</summary>
        private const int RiskBatchSize = 32;

        private const int RiskParallelism = 2;
        private const int RiskColumn = 3;

        /// <summary>Todos los archivos cargados; la lista en pantalla solo contiene los que pasan el filtro.</summary>
        private readonly List<ListViewItem> _allItems = new();

        private readonly CancellationTokenSource _closing = new();
        private CancellationTokenSource? _riskCancellation;
        private Task _riskScan = Task.CompletedTask;

        private PrivacyRisk MinimumRisk => comboRisk.SelectedIndex switch
        {
            1 => PrivacyRisk.High,
            2 => PrivacyRisk.Medium,
            3 => PrivacyRisk.Low,
            _ => PrivacyRisk.None
        };

        private bool PassesRiskFilter(ListViewItem item) =>
            MinimumRisk == PrivacyRisk.None || (item.Tag as FileEntry)?.Risk >= MinimumRisk;

        private static string DescribeRisk(FileEntry entry) => !entry.IsFile ? string.Empty
            : !entry.IsRiskKnown ? "…"
            : entry.Risk switch
            {
                PrivacyRisk.High => Strings.RiskHigh,
                PrivacyRisk.Medium => Strings.RiskMedium,
                PrivacyRisk.Low => Strings.RiskLow,
                PrivacyRisk.None => Strings.RiskNone,
                _ => "—"
            };

        private static void UpdateRiskCell(ListViewItem item)
        {
            if (item.Tag is not FileEntry entry) return;

            item.UseItemStyleForSubItems = false;
            var cell = item.SubItems[RiskColumn];
            cell.Text = DescribeRisk(entry);
            foreach (ListViewItem.ListViewSubItem other in item.SubItems) other.ForeColor = Palette.Text;
            cell.ForeColor = entry.Risk switch
            {
                PrivacyRisk.High => Palette.Error,
                PrivacyRisk.Medium => Palette.Warning,
                _ => Palette.Text
            };
        }

        private void OnRiskFilterChanged(object? sender, EventArgs e) => ApplyRiskFilter();

        /// <summary>Rehace la lista visible conservando la selección.</summary>
        private void ApplyRiskFilter()
        {
            var visible = _allItems.Where(PassesRiskFilter).ToArray();
            var shown = listViewFiles.Items.Cast<ListViewItem>().ToHashSet();

            if (visible.Length != shown.Count || !visible.All(shown.Contains))
            {
                var selected = SelectedItems.ToHashSet();
                listViewFiles.BeginUpdate();

                try
                {
                    listViewFiles.Items.Clear();
                    listViewFiles.Items.AddRange(visible);
                    foreach (var item in visible.Where(selected.Contains)) item.Selected = true;
                }
                finally
                {
                    listViewFiles.EndUpdate();
                }

                FitFileColumns();
                OnFileSelectionChanged(this, EventArgs.Empty);
            }

            UpdateCommandStates();

            if (MinimumRisk != PrivacyRisk.None)
            {
                SetStatus(string.Format(CultureInfo.CurrentCulture, Strings.StatusRiskFilter, visible.Length, _allItems.Count));
            }
        }

        /// <summary>Analiza en segundo plano los archivos cuyo riesgo aún no se conoce.</summary>
        private void StartRiskScan()
        {
            if (_isBusy || IsDisposed || _closing.IsCancellationRequested || !_riskScan.IsCompleted) return;

            _riskCancellation?.Dispose();
            _riskCancellation = CancellationTokenSource.CreateLinkedTokenSource(_closing.Token);
            _riskScan = ScanRiskAsync(_riskCancellation.Token);
        }

        private async Task StopRiskScanAsync()
        {
            _riskCancellation?.Cancel();
            await _riskScan.ConfigureAwait(true);
        }

        /// <summary>No lanza: un análisis interrumpido se retoma más tarde.</summary>
        private async Task ScanRiskAsync(CancellationToken token)
        {
            try
            {
                while (true)
                {
                    var batch = _allItems
                        .Where(item => item.Tag is FileEntry { IsFile: true, IsRiskKnown: false })
                        .Take(RiskBatchSize)
                        .Select(item => (Item: item, Entry: (FileEntry)item.Tag!, Path: ((FileEntry)item.Tag!).Path))
                        .ToArray();

                    if (batch.Length == 0) break;
                    var risks = new PrivacyRisk?[batch.Length];

                    await Task.Run(() => Parallel.For(0, batch.Length,
                        new ParallelOptions { MaxDegreeOfParallelism = RiskParallelism, CancellationToken = token },
                        index => risks[index] = AssessSafely(batch[index].Path, token)), token).ConfigureAwait(true);

                    if (token.IsCancellationRequested || IsDisposed) return;

                    for (int index = 0; index < batch.Length; index++)
                    {
                        // Si se renombró entretanto, se analizará en la próxima vuelta.
                        if (batch[index].Entry.Path != batch[index].Path) continue;

                        batch[index].Entry.SetRisk(risks[index]);
                        UpdateRiskCell(batch[index].Item);
                    }

                    if (MinimumRisk != PrivacyRisk.None) ApplyRiskFilter();
                }
            }
            catch (Exception ex) when (ex is OperationCanceledException or AggregateException)
            {
                // Se cerró la ventana o empezó una operación que necesita los archivos libres.
            }
        }

        private static PrivacyRisk? AssessSafely(string path, CancellationToken token)
        {
            try
            {
                return PrivacyAnalyzer.Assess(path, token);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                return null;   // un archivo ilegible no debe detener el análisis de los demás
            }
        }
    }
}
