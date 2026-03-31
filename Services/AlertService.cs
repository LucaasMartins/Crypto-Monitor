using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.IO;
using CryptoMonitor.Models;

namespace CryptoMonitor.Services
{
    /// <summary>
    /// Gerencia alertas de preço: criação, remoção, avaliação e persistência em JSON.
    /// </summary>
    public class AlertService
    {
        private readonly List<PriceAlert> _alerts = new();
        private const string AlertsFile = "alerts.json";

        public event Action<PriceAlert>? AlertTriggered;
        public IReadOnlyList<PriceAlert> Alerts => _alerts.AsReadOnly();

        public AlertService()
        {
            Load();
        }

        public PriceAlert AddAlert(string symbol, AlertCondition condition, decimal targetPrice)
        {
            var alert = new PriceAlert
            {
                Symbol = symbol.ToUpper(),
                Condition = condition,
                TargetPrice = targetPrice,
                IsTriggered = false
            };
            _alerts.Add(alert);
            Save();
            return alert;
        }

        public bool RemoveAlert(Guid id)
        {
            var alert = _alerts.FirstOrDefault(a => a.Id == id);
            if (alert == null) return false;
            _alerts.Remove(alert);
            Save();
            return true;
        }

        /// <summary>
        /// Avalia todos os alertas ativos para o símbolo recebido.
        /// Alertas disparados são marcados e removidos da lista ativa.
        /// </summary>
        public void Evaluate(string symbol, decimal currentPrice)
        {
            var toTrigger = _alerts
                .Where(a => !a.IsTriggered
                    && string.Equals(a.Symbol, symbol, StringComparison.OrdinalIgnoreCase)
                    && IsConditionMet(a, currentPrice))
                .ToList();

            foreach (var alert in toTrigger)
            {
                alert.IsTriggered = true;
                AlertTriggered?.Invoke(alert);
                _alerts.Remove(alert);
            }

            if (toTrigger.Any()) Save();
        }

        private static bool IsConditionMet(PriceAlert alert, decimal price) =>
            alert.Condition == AlertCondition.Above
                ? price >= alert.TargetPrice
                : price <= alert.TargetPrice;

        // ─── Persistência em JSON ─────────────────────────────────────────────

        public void Save()
        {
            try
            {
                var json = JsonSerializer.Serialize(_alerts, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(AlertsFile, json);
            }
            catch { /* silencioso */ }
        }

        private void Load()
        {
            try
            {
                if (!File.Exists(AlertsFile)) return;
                var json = File.ReadAllText(AlertsFile);
                var loaded = JsonSerializer.Deserialize<List<PriceAlert>>(json);
                if (loaded != null)
                {
                    // Apenas alertas não disparados
                    _alerts.AddRange(loaded.Where(a => !a.IsTriggered));
                }
            }
            catch { /* ignora arquivo corrompido */ }
        }
    }
}
