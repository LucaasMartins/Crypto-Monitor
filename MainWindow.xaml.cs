using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using CryptoMonitor.Models;
using CryptoMonitor.Services;

namespace CryptoMonitor
{
    public partial class MainWindow : Window
    {
        // ─── Serviços ─────────────────────────────────────────────────────────
        private readonly BinanceService _binance = new();
        private readonly AlertService _alertService = new();
        private readonly SettingsService _settings = new();
        private readonly NotificationService _notify = new();

        // ─── Coleções observáveis (binding WPF) ───────────────────────────────
        private readonly ObservableCollection<CryptoTicker> _tickers = new();
        private readonly ObservableCollection<PriceAlert> _alerts = new();
        private readonly ObservableCollection<string> _logs = new();

        // Cópia filtrada para o DataGrid (busca)
        private readonly ObservableCollection<CryptoTicker> _filteredTickers = new();

        // Dicionário para acesso O(1) por símbolo
        private readonly Dictionary<string, CryptoTicker> _tickerMap = new(StringComparer.OrdinalIgnoreCase);

        public MainWindow()
        {
            InitializeComponent();
            WireupServices();
            LoadInitialData();
        }

        // ─── Inicialização ────────────────────────────────────────────────────

        private void WireupServices()
        {
            // DataGrid usa coleção filtrada
            GridPrices.ItemsSource = _filteredTickers;
            AlertsList.ItemsSource = _alerts;
            LogList.ItemsSource = _logs;

            // Popula alertas salvos
            foreach (var a in _alertService.Alerts)
                _alerts.Add(a);
            UpdateAlertCount();

            // Eventos da Binance
            _binance.PriceReceived += OnPriceReceived;
            _binance.LogMessage += msg => Dispatch(() => AddLog(msg));
            _binance.Connected += () => Dispatch(() => SetConnectionState(true));
            _binance.Disconnected += () => Dispatch(() => SetConnectionState(false));

            // Eventos do AlertService
            _alertService.AlertTriggered += OnAlertTriggered;

            // Placeholder busca
            TxtSearch.TextChanged += (_, _) => UpdateSearchPlaceholder();
        }

        private void LoadInitialData()
        {
            foreach (var sym in _settings.WatchedSymbols)
                EnsureTicker(sym);

            RefreshFilteredList(TxtSearch.Text);
            AddLog("[INFO] Símbolos carregados. Clique em Conectar.");
        }

        // ─── Conexão WebSocket ────────────────────────────────────────────────

        private async void BtnConnect_Click(object sender, RoutedEventArgs e)
        {
            BtnConnect.IsEnabled = false;
            AddLog("[INFO] Iniciando conexão com a Binance...");

            var symbols = _settings.WatchedSymbols.ToList();

            // Busca preços iniciais via REST
            TxtStatus.Text = "Buscando preços iniciais...";
            var initial = await _binance.FetchInitialPricesAsync(symbols);

            foreach (var (sym, (price, change, vol)) in initial)
                UpdateTicker(sym, price, change, vol);

            // Conecta WebSocket
            await _binance.ConnectAsync(symbols);
        }

        private async void BtnDisconnect_Click(object sender, RoutedEventArgs e)
        {
            await _binance.DisconnectAsync();
        }

        private void SetConnectionState(bool connected)
        {
            StatusDot.Fill = connected
                ? new SolidColorBrush(Color.FromRgb(0x3F, 0xB9, 0x50))
                : new SolidColorBrush(Color.FromRgb(0xDA, 0x36, 0x33));

            StatusText.Text = connected ? "Conectado" : "Desconectado";
            BtnConnect.IsEnabled = !connected;
            BtnDisconnect.IsEnabled = connected;
            TxtStatus.Text = connected ? "Recebendo dados em tempo real..." : "Conexão encerrada.";
        }

        // ─── Dados em tempo real ──────────────────────────────────────────────

        private void OnPriceReceived(string symbol, decimal price, decimal change, decimal volume)
        {
            Dispatch(() =>
            {
                UpdateTicker(symbol, price, change, volume);
                _alertService.Evaluate(symbol, price);
                TxtLastUpdate.Text = $"Último tick: {DateTime.Now:HH:mm:ss.fff}";
            });
        }

        private void UpdateTicker(string symbol, decimal price, decimal change, decimal volume)
        {
            if (_tickerMap.TryGetValue(symbol, out var ticker))
            {
                ticker.Price = price;
                ticker.PriceChangePercent = change;
                ticker.Volume = volume;
                ticker.LastUpdatedTime = DateTime.Now;
            }
        }

        private CryptoTicker EnsureTicker(string symbol)
        {
            symbol = symbol.ToUpper();
            if (!_tickerMap.TryGetValue(symbol, out var ticker))
            {
                ticker = new CryptoTicker { Symbol = symbol };
                _tickerMap[symbol] = ticker;
                _tickers.Add(ticker);
            }
            return ticker;
        }

        // ─── Gerenciamento de símbolos ────────────────────────────────────────

        private async void BtnAddSymbol_Click(object sender, RoutedEventArgs e)
        {
            var sym = TxtNewSymbol.Text.Trim().ToUpper();
            if (string.IsNullOrWhiteSpace(sym)) return;

            if (_tickerMap.ContainsKey(sym))
            {
                AddLog($"[AVISO] {sym} já está sendo monitorado.");
                TxtNewSymbol.Clear();
                return;
            }

            EnsureTicker(sym);
            _settings.AddSymbol(sym);
            RefreshFilteredList(TxtSearch.Text);
            TxtNewSymbol.Clear();
            AddLog($"[INFO] Símbolo adicionado: {sym}");

            // Reconecta com a lista atualizada (se estiver conectado)
            if (_binance.IsConnected)
                await _binance.ReconnectWithSymbolsAsync(_settings.WatchedSymbols);
        }

        private async void BtnRemoveSymbol_Click(object sender, RoutedEventArgs e)
        {
            if (sender is System.Windows.Controls.Button btn && btn.Tag is string sym)
            {
                if (_tickerMap.TryGetValue(sym, out var ticker))
                {
                    _tickers.Remove(ticker);
                    _tickerMap.Remove(sym);
                }

                _settings.RemoveSymbol(sym);
                RefreshFilteredList(TxtSearch.Text);
                AddLog($"[INFO] Símbolo removido: {sym}");

                if (_binance.IsConnected && _settings.WatchedSymbols.Any())
                    await _binance.ReconnectWithSymbolsAsync(_settings.WatchedSymbols);
            }
        }

        // ─── Busca / filtro ───────────────────────────────────────────────────

        private void TxtSearch_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
        {
            RefreshFilteredList(TxtSearch.Text);
        }

        private void RefreshFilteredList(string filter)
        {
            _filteredTickers.Clear();
            var filtered = string.IsNullOrWhiteSpace(filter)
                ? _tickers
                : (IEnumerable<CryptoTicker>)_tickers.Where(t =>
                    t.Symbol.Contains(filter.Trim(), StringComparison.OrdinalIgnoreCase));

            foreach (var t in filtered)
                _filteredTickers.Add(t);
        }

        private void UpdateSearchPlaceholder()
        {
            SearchPlaceholder.Visibility = string.IsNullOrEmpty(TxtSearch.Text)
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        // ─── Alertas ──────────────────────────────────────────────────────────

        private void BtnAddAlert_Click(object sender, RoutedEventArgs e)
        {
            var sym = TxtAlertSymbol.Text.Trim().ToUpper();
            var priceText = TxtAlertPrice.Text.Trim().Replace(",", ".");

            if (string.IsNullOrWhiteSpace(sym))
            {
                MessageBox.Show("Informe o símbolo do ativo.", "Validação", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!decimal.TryParse(priceText, System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out var targetPrice) || targetPrice <= 0)
            {
                MessageBox.Show("Informe um valor de preço válido.", "Validação", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var condition = CmbAlertCondition.SelectedIndex == 0
                ? AlertCondition.Above
                : AlertCondition.Below;

            var alert = _alertService.AddAlert(sym, condition, targetPrice);
            _alerts.Add(alert);
            UpdateAlertCount();

            TxtAlertSymbol.Clear();
            TxtAlertPrice.Clear();

            AddLog($"[ALERTA] Criado: {sym} {alert.Description}");
        }

        private void BtnRemoveAlert_Click(object sender, RoutedEventArgs e)
        {
            if (sender is System.Windows.Controls.Button btn && btn.Tag is Guid id)
            {
                var alert = _alerts.FirstOrDefault(a => a.Id == id);
                if (alert != null)
                {
                    _alerts.Remove(alert);
                    _alertService.RemoveAlert(id);
                    UpdateAlertCount();
                    AddLog($"[ALERTA] Removido: {alert.Symbol} {alert.Description}");
                }
            }
        }

        private void OnAlertTriggered(PriceAlert alert)
        {
            Dispatch(() =>
            {
                var triggered = _alerts.FirstOrDefault(a => a.Id == alert.Id);
                if (triggered != null) _alerts.Remove(triggered);
                UpdateAlertCount();

                AddLog($"🔔 ALERTA DISPARADO! {alert.Symbol} — {alert.Description}");
                _notify.ShowAlert(alert.Symbol, alert.Description, alert.TargetPrice, alert.TargetPrice);
            });
        }

        private void UpdateAlertCount()
        {
            AlertCount.Text = $"{_alerts.Count} alerta{(_alerts.Count != 1 ? "s" : "")}";
        }

        // ─── Log ──────────────────────────────────────────────────────────────

        private void AddLog(string message)
        {
            var entry = $"[{DateTime.Now:HH:mm:ss}] {message}";
            _logs.Insert(0, entry); // mais recente no topo

            // Limita a 200 entradas
            while (_logs.Count > 200)
                _logs.RemoveAt(_logs.Count - 1);
        }

        private void BtnClearLog_Click(object sender, RoutedEventArgs e)
        {
            _logs.Clear();
        }

        // ─── Utilitários ──────────────────────────────────────────────────────

        /// <summary>Garante execução na thread da UI.</summary>
        private void Dispatch(Action action)
        {
            if (Dispatcher.CheckAccess())
                action();
            else
                Dispatcher.Invoke(action);
        }

        private async void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            await _binance.DisconnectAsync();
            _binance.Dispose();
        }
    }
}
