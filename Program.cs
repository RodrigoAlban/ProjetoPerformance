using System;
using System.Buffers;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;

// Pequeno conjunto de benchmarks para demonstrar desempenho do C# / CLR / JIT.
// Executar em Release para ver otimizações reais do JIT:
// dotnet run -c Release -- 10000000

class Benchmark
{
	public static void Run(string name, Action<int> action, int ops, int warmups = 2, int runs = 5)
	{
		Console.WriteLine($"\n=== {name} ===");

		// Warm-up to trigger JIT and caches
		for (int i = 0; i < warmups; i++)
		{
			action(ops);
		}

		GC.Collect();
		GC.WaitForPendingFinalizers();
		GC.Collect();

	var times = new List<double>(runs);
		var proc = Process.GetCurrentProcess();
		var gc0Before = GC.CollectionCount(0);
		var gc1Before = GC.CollectionCount(1);
		var gc2Before = GC.CollectionCount(2);
		var cpuBefore = proc.TotalProcessorTime;

		for (int r = 0; r < runs; r++)
		{
			var sw = Stopwatch.StartNew();
			action(ops);
			sw.Stop();
			times.Add(sw.Elapsed.TotalMilliseconds);
		}

		var cpuAfter = proc.TotalProcessorTime;
		var gc0After = GC.CollectionCount(0);
		var gc1After = GC.CollectionCount(1);
		var gc2After = GC.CollectionCount(2);

	double avgMs = times.Average();
	double minMs = times.Min();
		double opsPerSec = ops / (avgMs / 1000.0);

	Console.WriteLine($"operações: {ops:N0}");
	Console.WriteLine($"tempo médio: {avgMs:F3} ms (execuções={runs}, min={minMs:F3} ms)");
	Console.WriteLine($"operações por segundo: {opsPerSec:N0}");
	Console.WriteLine($"tempo de CPU consumido: {(cpuAfter - cpuBefore).TotalMilliseconds:F2} ms");
	Console.WriteLine($"Coleções GC: gen0={gc0After - gc0Before}, gen1={gc1After - gc1Before}, gen2={gc2After - gc2Before}");
	}
}

class Program
{
	static void Main(string[] args)
	{
	Console.WriteLine("Demonstração de desempenho C# - CLR/JIT/RUNTIME\n(Execute em Release para melhores resultados)");

		int scale = 10_000_000; // default
		if (args.Length > 0 && int.TryParse(args[0], out var parsed))
		{
			scale = parsed;
		}

		// Prepare data for some tests (allocated once)
		var array = Enumerable.Range(0, Math.Max(1, scale)).Select(i => (int)(i & 0xFF)).ToArray();
		var floatArray = Enumerable.Range(0, Math.Max(1, scale)).Select(i => (float)(i & 0xFF)).ToArray();

	// 1) Laço simples
	Benchmark.Run("Laço simples (incremento)", ops =>
		{
			long s = 0;
			for (int i = 0; i < ops; i++) s += 1;
			// avoid optimization-out
			if (s == long.MinValue) Console.WriteLine(s);
		}, ops: scale);

	// 2) Loops aninhados (aprox. ops = n*n)
	Benchmark.Run("Loops aninhados (quadrado)", ops =>
		{
			int n = (int)Math.Sqrt(ops);
			int c = 0;
			for (int i = 0; i < n; i++)
				for (int j = 0; j < n; j++)
					c++;
			if (c == int.MinValue) Console.WriteLine(c);
		}, ops: scale);

	// 3) Soma de array (pré-alocado) - somente leitura
	Benchmark.Run("Soma de array (pré-alocado)", ops =>
		{
			long s = 0;
			var a = array;
			int len = Math.Min(a.Length, ops);
			for (int i = 0; i < len; i++) s += a[i];
			if (s == long.MinValue) Console.WriteLine(s);
		}, ops: scale);

	// 4) Criação de array + soma (inclui custo de alocação)
	Benchmark.Run("Criar array + soma (alocação)", ops =>
		{
			int len = Math.Min(ops, 10000000);
			var a = new int[len];
			for (int i = 0; i < len; i++) a[i] = i & 0xFF;
			long s = 0;
			for (int i = 0; i < len; i++) s += a[i];
			if (s == long.MinValue) Console.WriteLine(s);
		}, ops: Math.Min(scale, 1_000_000));

	// 5) Sobrecarga de chamada de método (sem inline) vs trabalho inline
	Benchmark.Run("Chamada de método (sem inlining)", ops =>
		{
			long s = 0;
			for (int i = 0; i < ops; i++) s += CalledNoInline(i);
			if (s == long.MinValue) Console.WriteLine(s);
		}, ops: scale);

	Benchmark.Run("Trabalho inline (mesmo trabalho no laço)", ops =>
		{
			long s = 0;
			for (int i = 0; i < ops; i++) s += i;
			if (s == long.MinValue) Console.WriteLine(s);
		}, ops: scale);

	// 6) Iteração com Span<T>
	Benchmark.Run("Iteração Span (Array.AsSpan)", ops =>
		{
			var a = array;
			var span = a.AsSpan(0, Math.Min(a.Length, ops));
			long s = 0;
			for (int i = 0; i < span.Length; i++) s += span[i];
			if (s == long.MinValue) Console.WriteLine(s);
		}, ops: scale);

		// 7) SIMD Vector<float> sum (if available)
		if (Vector.IsHardwareAccelerated)
		{
			Benchmark.Run("Soma SIMD Vector<float>", ops =>
			{
				var a = floatArray;
				int len = Math.Min(a.Length, ops);
				int vecSize = Vector<float>.Count;
				int i = 0;
				var acc = Vector<float>.Zero;
				for (; i + vecSize <= len; i += vecSize)
				{
					var v = new Vector<float>(a, i);
					acc += v;
				}
				float tail = 0;
				for (; i < len; i++) tail += a[i];
				float sum = 0;
				for (int j = 0; j < Vector<float>.Count; j++) sum += acc[j];
				sum += tail;
				if (sum == float.MinValue) Console.WriteLine(sum);
			}, ops: scale);
		}

		Console.WriteLine("\nBenchmarks finalizados.\n");

		// Legenda / Explicação em português
		Console.WriteLine("Legenda:");
		Console.WriteLine("- operações: número de iterações ou 'trabalhos' executados neste teste.");
		Console.WriteLine("- tempo médio: média do tempo (ms) gasto por execução após warming-up; min é o menor tempo observado.");
		Console.WriteLine("- operações por segundo: taxa aproximada de operações por segundo (ops/sec = operações / tempo_médio).");
		Console.WriteLine("- tempo de CPU consumido: tempo de CPU usado pelo processo durante as execuções (ms) — dá ideia do custo de CPU real.");
		Console.WriteLine("- Coleções GC: número de coletas do Garbage Collector por geração ocorridas durante as medições (gen0/gen1/gen2).");
		Console.WriteLine("\nInterpretação rápida: tempos menores e ops/sec maiores indicam melhor performance. GC frequente pode afetar a latência e throughput.");
	}

	[MethodImpl(MethodImplOptions.NoInlining)]
	static int CalledNoInline(int i) => i;
}
