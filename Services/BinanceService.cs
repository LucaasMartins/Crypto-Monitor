using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CryptoMonitor.Models;

namespace CryptoMonitor.Services
{
    /// <summary>
    /// Conecta à API da Binance via WebSocket (stream de mini-ticker) 
    /// e via REST para carregamento inicial dos dados.
    /// </summary>
    public class BinanceService : IDisposable
    {
        private const string WsBaseUrl = "wss://stream.binance.com:9443/stream?streams=";
        private const string RestBaseUrl = "https://api.binance.com/api/v3";

        private ClientWebSocket? _ws;
        private CancellationTokenSource? _cts;
        private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(10) };

        public event Action<string, decimal, decimal, decimal>? PriceReceived;
        // Parâmetros: symbol, price, priceChangePercent, volume
        public event Action<string>? LogMessage;
        public event Action? Connected;
        public event Action? Disconnected;

        public bool IsConnected => _ws?.State == WebSocketState.Open;

        // ─── REST: preço inicial de um conjunto de símbolos ───────────────────

        public async Task<Dictionary<string, (decimal price, decimal change, decimal volume)>>
            FetchInitialPricesAsync(IEnumerable<string> symbols)
        {
            var result = new Dictionary<string, (decimal, decimal, decimal)>(StringComparer.OrdinalIgnoreCase);

            try
            {
                // 24hr ticker para vários símbolos (endpoint aceita array JSON)
                var symbolsJson = "[" + string.Join(",", symbols.Select(s => $"\"{s.ToUpper()}\"")) + "]";
                var url = $"{RestBaseUrl}/ticker/24hr?symbols={Uri.EscapeDataString(symbolsJson)}";

                var json = await _http.GetStringAsync(url);
                using var doc = JsonDocument.Parse(json);

                foreach (var el in doc.RootElement.EnumerateArray())
                {
                    var sym = el.GetProperty("symbol").GetString() ?? "";
                    var price = decimal.Parse(el.GetProperty("lastPrice").GetString() ?? "0",
                        System.Globalization.CultureInfo.InvariantCulture);
                    var change = decimal.Parse(el.GetProperty("priceChangePercent").GetString() ?? "0",
                        System.Globalization.CultureInfo.InvariantCulture);
                    var vol = decimal.Parse(el.GetProperty("quoteVolume").GetString() ?? "0",
                        System.Globalization.CultureInfo.InvariantCulture);

                    result[sym] = (price, change, vol);
                }
            }
            catch (Exception ex)
            {
                LogMessage?.Invoke($"[ERRO REST] {ex.Message}");
            }

            return result;
        }

        // ─── WebSocket: stream combinado de mini-tickers ──────────────────────

        public async Task ConnectAsync(IEnumerable<string> symbols)
        {
            await DisconnectAsync();

            _cts = new CancellationTokenSource();
            _ws = new ClientWebSocket();

            // Monta URL: /stream?streams=btcusdt@miniTicker/ethusdt@miniTicker/...
            var streams = string.Join("/",
                symbols.Select(s => $"{s.ToLower()}@miniTicker"));

            var uri = new Uri(WsBaseUrl + streams);

            try
            {
                LogMessage?.Invoke($"[WS] Conectando a {uri}");
                await _ws.ConnectAsync(uri, _cts.Token);
                LogMessage?.Invoke("[WS] Conectado! Aguardando dados...");
                Connected?.Invoke();

                _ = Task.Run(() => ReceiveLoopAsync(_cts.Token), _cts.Token);
            }
            catch (Exception ex)
            {
                LogMessage?.Invoke($"[ERRO WS] {ex.Message}");
                Disconnected?.Invoke();
            }
        }

        /// <summary>
        /// Adiciona um novo símbolo ao stream sem derrubar a conexão atual.
        /// A Binance não suporta SUBSCRIBE em JSON pelo stream URL, então reconectamos.
        /// </summary>
        public async Task ReconnectWithSymbolsAsync(IEnumerable<string> symbols)
        {
            await ConnectAsync(symbols);
        }

        private async Task ReceiveLoopAsync(CancellationToken ct)
        {
            var buffer = new byte[8192];

            try
            {
                while (_ws!.State == WebSocketState.Open && !ct.IsCancellationRequested)
                {
                    var sb = new StringBuilder();
                    WebSocketReceiveResult result;

                    do
                    {
                        result = await _ws.ReceiveAsync(buffer, ct);
                        sb.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));
                    }
                    while (!result.EndOfMessage);

                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        LogMessage?.Invoke("[WS] Servidor fechou a conexão.");
                        break;
                    }

                    ParseMessage(sb.ToString());
                }
            }
            catch (OperationCanceledException) { /* normal ao desconectar */ }
            catch (Exception ex)
            {
                LogMessage?.Invoke($"[ERRO WS] Loop: {ex.Message}");
            }
            finally
            {
                Disconnected?.Invoke();
                LogMessage?.Invoke("[WS] Desconectado.");
            }
        }

        /// <summary>
        /// Parseia o JSON do stream combinado.
        /// Formato: { "stream": "btcusdt@miniTicker", "data": { ... } }
        /// </summary>
        private void ParseMessage(string json)
        {
            try
            {
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                // Stream combinado tem propriedade "data"
                JsonElement data = root.TryGetProperty("data", out var d) ? d : root;

                // e: "24hrMiniTicker"
                if (!data.TryGetProperty("e", out var eventType)) return;
                if (eventType.GetString() != "24hrMiniTicker") return;

                var sym = data.GetProperty("s").GetString() ?? "";
                var price = decimal.Parse(data.GetProperty("c").GetString() ?? "0",
                    System.Globalization.CultureInfo.InvariantCulture);
                var open = decimal.Parse(data.GetProperty("o").GetString() ?? "0",
                    System.Globalization.CultureInfo.InvariantCulture);
                var vol = decimal.Parse(data.GetProperty("q").GetString() ?? "0",
                    System.Globalization.CultureInfo.InvariantCulture);

                var changePct = open > 0 ? ((price - open) / open) * 100m : 0m;

                PriceReceived?.Invoke(sym, price, changePct, vol);
            }
            catch { /* ignora frames malformados */ }
        }

        public async Task DisconnectAsync()
        {
            _cts?.Cancel();

            if (_ws != null && _ws.State == WebSocketState.Open)
            {
                try
                {
                    await _ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "Bye", CancellationToken.None);
                }
                catch { }
            }

            _ws?.Dispose();
            _ws = null;
        }

        public void Dispose()
        {
            _cts?.Cancel();
            _ws?.Dispose();
            _http.Dispose();
            GC.SuppressFinalize(this);
        }
    }
}
