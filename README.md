# DeepTradesOrderFlow — ATAS Custom Indicator

Indicador personalizado para **ATAS (OrderFlow Trading API)** inspirado en la metodología *Deep Trades*.

## Estructura

```
├── DeepTradesOrderFlow.csproj
├── DeepTradesOrderFlow.cs
├── README.md
└── out/
    ├── DeepTradesOrderFlow.dll
    └── DeepTradesOrderFlow.deps.json
```

## Compilar

```bash
dotnet build -c Release -o out
```

## Instalar

Copiar `out/DeepTradesOrderFlow.dll` a `%APPDATA%\ATAS X\Indicators\`.
