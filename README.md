C# Performance Demo

Este pequeno projeto demonstra vários micro-benchmarks para ilustrar características de desempenho do C# / CLR / JIT.

Como rodar (Windows PowerShell):

```powershell
# Build in Release
dotnet build -c Release

# Run with default scale (10_000_000)
dotnet run -c Release -- 10000000

# Ou rodar com escala menor para testes rápidos
dotnet run -c Release -- 1000000
```

Notas:
- Execute em Release para que o JIT aplique otimizações reais.
- Compare resultados com e sem `Vector.IsHardwareAccelerated` para ver ganhos SIMD quando suportado.
- Os testes fazem warming-up e várias repetições; ajusta os parâmetros em `Program.cs` se desejar.
