using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media;

namespace CryptoMonitor.Models
{
    /// <summary>
    /// Representa um ativo monitorado com dados em tempo real da Binance.
    /// Implementa INotifyPropertyChanged para binding reativo no WPF.
    /// </summary>
    public class CryptoTicker : INotifyPropertyChanged
    {
        private string _symbol = string.Empty;
        private decimal _price;
        private decimal _priceChangePercent;
        private decimal _volume;
        private decimal _previousPrice;
        private DateTime _lastUpdated;

        public string Symbol
        {
            get => _symbol;
            set { _symbol = value; OnPropertyChanged(); }
        }

        public decimal Price
        {
            get => _price;
            set
            {
                _previousPrice = _price;
                _price = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(PriceFormatted));
                OnPropertyChanged(nameof(PriceColor));
            }
        }

        public decimal PriceChangePercent
        {
            get => _priceChangePercent;
            set
            {
                _priceChangePercent = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ChangeFormatted));
                OnPropertyChanged(nameof(ChangeColor));
            }
        }

        public decimal Volume
        {
            get => _volume;
            set
            {
                _volume = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(VolumeFormatted));
            }
        }

        public DateTime LastUpdatedTime
        {
            get => _lastUpdated;
            set
            {
                _lastUpdated = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(LastUpdated));
            }
        }

        // --- Propriedades formatadas para exibição ---

        public string PriceFormatted => Price >= 1
            ? $"$ {Price:N2}"
            : $"$ {Price:N6}";

        public string ChangeFormatted => PriceChangePercent >= 0
            ? $"▲ {PriceChangePercent:N2}%"
            : $"▼ {Math.Abs(PriceChangePercent):N2}%";

        public string VolumeFormatted
        {
            get
            {
                if (Volume >= 1_000_000_000) return $"{Volume / 1_000_000_000:N2}B";
                if (Volume >= 1_000_000) return $"{Volume / 1_000_000:N2}M";
                if (Volume >= 1_000) return $"{Volume / 1_000:N2}K";
                return Volume.ToString("N2");
            }
        }

        public string LastUpdated => _lastUpdated == default ? "--:--" : _lastUpdated.ToString("HH:mm:ss");

        /// <summary>
        /// Verde se o preço subiu em relação ao tick anterior, vermelho se caiu.
        /// </summary>
        public Brush PriceColor
        {
            get
            {
                if (_previousPrice == 0 || _price == _previousPrice)
                    return new SolidColorBrush(Color.FromRgb(0xC9, 0xD1, 0xD9)); // neutro
                return _price > _previousPrice
                    ? new SolidColorBrush(Color.FromRgb(0x3F, 0xB9, 0x50))  // verde Binance
                    : new SolidColorBrush(Color.FromRgb(0xF8, 0x51, 0x49)); // vermelho
            }
        }

        public Brush ChangeColor => PriceChangePercent >= 0
            ? new SolidColorBrush(Color.FromRgb(0x3F, 0xB9, 0x50))
            : new SolidColorBrush(Color.FromRgb(0xF8, 0x51, 0x49));

        public event PropertyChangedEventHandler? PropertyChanged;

        protected void OnPropertyChanged([CallerMemberName] string? name = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    /// <summary>
    /// Alerta de preço configurável pelo usuário.
    /// </summary>
    public class PriceAlert
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string Symbol { get; set; } = string.Empty;
        public decimal TargetPrice { get; set; }
        public AlertCondition Condition { get; set; }
        public bool IsTriggered { get; set; }

        public string Description => Condition == AlertCondition.Above
            ? $"Acima de $ {TargetPrice:N2}"
            : $"Abaixo de $ {TargetPrice:N2}";
    }

    public enum AlertCondition
    {
        Above,
        Below
    }
}
