using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace CryptoMonitor.Services
{
    /// <summary>
    /// Persiste a lista de símbolos monitorados em um arquivo JSON local.
    /// </summary>
    public class SettingsService
    {
        private const string SettingsFile = "settings.json";

        private class AppSettings
        {
            public List<string> WatchedSymbols { get; set; } = new();
        }

        private AppSettings _settings = new();

        public SettingsService()
        {
            Load();
        }

        public IReadOnlyList<string> WatchedSymbols => _settings.WatchedSymbols.AsReadOnly();

        public void SetWatchedSymbols(IEnumerable<string> symbols)
        {
            _settings.WatchedSymbols = new List<string>(symbols);
            Save();
        }

        public void AddSymbol(string symbol)
        {
            var upper = symbol.ToUpper().Trim();
            if (!_settings.WatchedSymbols.Contains(upper))
            {
                _settings.WatchedSymbols.Add(upper);
                Save();
            }
        }

        public void RemoveSymbol(string symbol)
        {
            _settings.WatchedSymbols.Remove(symbol.ToUpper().Trim());
            Save();
        }

        private void Save()
        {
            try
            {
                var json = JsonSerializer.Serialize(_settings, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(SettingsFile, json);
            }
            catch { }
        }

        private void Load()
        {
            try
            {
                if (!File.Exists(SettingsFile))
                {
                    // Símbolos padrão para a primeira execução
                    _settings.WatchedSymbols = new List<string>
                    {
                        "BTCUSDT", "ETHUSDT", "BNBUSDT", "SOLUSDT", "XRPUSDT"
                    };
                    Save();
                    return;
                }

                var json = File.ReadAllText(SettingsFile);
                _settings = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
            }
            catch
            {
                _settings = new AppSettings();
            }
        }
    }
}
