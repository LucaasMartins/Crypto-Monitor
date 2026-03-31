using System;
using System.Windows;

namespace CryptoMonitor.Services
{
    /// <summary>
    /// Exibe notificações de alerta ao usuário via MessageBox (compatível com qualquer Windows).
    /// Para notificações toast nativas, pode ser estendido com Windows.UI.Notifications.
    /// </summary>
    public class NotificationService
    {
        public void ShowAlert(string symbol, string condition, decimal targetPrice, decimal currentPrice)
        {
            var conditionText = condition.Contains("cima") || condition.Contains("Above")
                ? "ultrapassou ▲"
                : "caiu abaixo de ▼";

            var message =
                $"🔔  ALERTA DISPARADO!\n\n" +
                $"Símbolo : {symbol}\n" +
                $"Condição: Preço {conditionText} $ {targetPrice:N2}\n" +
                $"Preço atual: $ {currentPrice:N6}\n\n" +
                $"Horário: {DateTime.Now:HH:mm:ss}";

            Application.Current?.Dispatcher.Invoke(() =>
            {
                MessageBox.Show(
                    message,
                    "Crypto Monitor — Alerta de Preço",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            });
        }
    }
}
