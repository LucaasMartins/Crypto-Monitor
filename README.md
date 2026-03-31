# 🪙 Crypto Monitor — Binance Real-Time

Este projeto foi um estudo inicial meu com o Claude Code, estou estudando e me informando melhor sobre o funcionamento dela para me auxiliar na criação de projetos.

Monitor de criptomoedas em tempo real com sistema de alertas de preço.
Desenvolvido em C# / WPF (.NET 8), sem dependências externas.

---

## 📋 Requisitos

- Windows 10/11
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (para compilar)
- Ou apenas o **.NET 8 Runtime** (para rodar o executável compilado)
- Conexão com a internet (API pública da Binance — sem chave necessária)

---

## 🚀 Como Compilar e Executar

### Via linha de comando (recomendado)

```bash
# Clone ou extraia o projeto
cd CryptoMonitor

# Restaura e compila
dotnet build

# Executa direto
dotnet run

# Ou gera executável standalone
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
# O .exe estará em: bin\Release\net8.0-windows\win-x64\publish\
```

### Via Visual Studio 2022
1. Abra `CryptoMonitor.csproj`
2. Pressione `F5` para rodar em debug
3. `Ctrl+Shift+B` para compilar

---

## 🎯 Funcionalidades

### Monitoramento em Tempo Real
- Conecta via **WebSocket** ao stream `miniTicker` da Binance
- Atualiza preços em tempo real com **destaque de cor**:
  - 🟢 Verde = preço subiu em relação ao tick anterior
  - 🔴 Vermelho = preço caiu
- Exibe: Preço atual, Variação 24h, Volume 24h, Horário da última atualização

### Gestão de Símbolos
- Símbolos padrão: BTC, ETH, BNB, SOL, XRP (todos em USDT)
- Adicione qualquer par listado na Binance (ex: `ADAUSDT`, `DOGEUSDT`)
- Remova símbolos com o botão ✕ na tabela
- **Busca em tempo real** na barra de pesquisa
- Lista salva automaticamente entre sessões (`settings.json`)

### Sistema de Alertas 🔔
- Crie alertas para qualquer símbolo monitorado
- Condições:
  - **Preço acima de ▲** — dispara quando o preço ultrapassar o valor
  - **Preço abaixo de ▼** — dispara quando o preço cair abaixo do valor
- Alertas disparados:
  - Exibem notificação na tela (MessageBox)
  - Registram no log de eventos
  - São removidos automaticamente após disparo
- Alertas persistem entre sessões (`alerts.json`)

### Log de Eventos
- Registro com timestamp de todas as ações
- Eventos de conexão, adição/remoção de símbolos, alertas disparados
- Botão "Limpar" para resetar

---

## 📁 Estrutura do Projeto

```
CryptoMonitor/
├── Models/
│   └── CryptoTicker.cs      # Modelo de dados + INotifyPropertyChanged
├── Services/
│   ├── BinanceService.cs    # WebSocket + REST (HttpClient, async/await)
│   ├── AlertService.cs      # Lógica de alertas + persistência JSON
│   ├── SettingsService.cs   # Persistência de símbolos monitorados
│   └── NotificationService.cs # Notificações ao usuário
├── MainWindow.xaml          # Interface WPF (XAML)
├── MainWindow.xaml.cs       # Code-behind (lógica da UI)
├── App.xaml / App.xaml.cs   # Ponto de entrada
└── CryptoMonitor.csproj     # Projeto .NET 8 WPF
```

---

## 🔧 Tecnologias Demonstradas

| Tecnologia | Uso no Projeto |
|---|---|
| `async/await` | Toda comunicação com a Binance é assíncrona |
| `HttpClient` | Busca de preços iniciais via REST API |
| `ClientWebSocket` | Stream de preços em tempo real |
| `System.Text.Json` | Desserialização das respostas JSON |
| `INotifyPropertyChanged` | Binding reativo no WPF |
| `ObservableCollection<T>` | Atualização automática do DataGrid |
| `Dispatcher.Invoke` | Thread-safety (UI thread) |
| Persistência JSON | Salva configurações e alertas localmente |

---

## 📡 API da Binance (sem autenticação)

| Endpoint | Uso |
|---|---|
| `GET /api/v3/ticker/24hr` | Preços iniciais (REST) |
| `wss://stream.binance.com:9443/stream?streams=...@miniTicker` | Stream em tempo real |

Não é necessário cadastro nem chave de API — são endpoints públicos.

---

## 💡 Possíveis Extensões

- [ ] Gráfico de histórico de preço com LiveCharts2
- [ ] Notificações toast nativas do Windows (WinRT)
- [ ] Suporte a múltiplas moedas base (BTC, ETH, BNB)
- [ ] Export de histórico para CSV/Excel
- [ ] Tema claro / escuro toggleável
