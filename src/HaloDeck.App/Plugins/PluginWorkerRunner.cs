using System.IO;
using System.Reflection;
using System.Runtime.Loader;
using System.Text;

namespace HaloDeck.App.Plugins;

/// <summary>
/// Lightweight in-process .NET 8 plugin worker host invoked via:
///   HaloDeck.exe --plugin-worker &lt;path-to-plugin.dll&gt; [-- &lt;worker-args...&gt;]
/// Allows C# plugins to ship ~30 KB framework-dependent assemblies without requiring
/// any separate .NET Runtime installation on the user's handheld.
/// </summary>
public static class PluginWorkerRunner
{
    public const string Flag = "--plugin-worker";

    public static bool TryRun(string[] args, out int exitCode)
    {
        exitCode = 0;
        if (args.Length == 0)
        {
            return false;
        }

        int flagIndex = Array.FindIndex(args, a => string.Equals(a, Flag, StringComparison.OrdinalIgnoreCase));
        if (flagIndex < 0)
        {
            return false;
        }

        exitCode = Run(args);
        return true;
    }

    public static int Run(string[] args)
    {
        var utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        try
        {
            Console.SetIn(new StreamReader(Console.OpenStandardInput(), utf8NoBom, detectEncodingFromByteOrderMarks: true));
            Console.SetOut(new StreamWriter(Console.OpenStandardOutput(), utf8NoBom) { AutoFlush = true });
            Console.SetError(new StreamWriter(Console.OpenStandardError(), utf8NoBom) { AutoFlush = true });
        }
        catch
        {
            // Ignore when standard streams are unavailable
        }

        int flagIndex = Array.FindIndex(args, a => string.Equals(a, Flag, StringComparison.OrdinalIgnoreCase));
        if (flagIndex < 0 || flagIndex + 1 >= args.Length)
        {
            Console.Error.WriteLine("[plugin-worker] Missing plugin assembly path after --plugin-worker.");
            return 2;
        }

        string rawDllPath = args[flagIndex + 1];
        if (string.IsNullOrWhiteSpace(rawDllPath))
        {
            Console.Error.WriteLine("[plugin-worker] Empty plugin assembly path.");
            return 2;
        }

        string fullDllPath = Path.GetFullPath(rawDllPath);
        if (!File.Exists(fullDllPath))
        {
            Console.Error.WriteLine($"[plugin-worker] Assembly not found: {fullDllPath}");
            return 2;
        }

        var workerArgs = new List<string>();
        for (int i = flagIndex + 2; i < args.Length; i++)
        {
            if (workerArgs.Count == 0 && args[i] == "--")
            {
                continue;
            }
            workerArgs.Add(args[i]);
        }

        try
        {
            var loadContext = new PluginWorkerLoadContext(fullDllPath);
            Assembly assembly = loadContext.LoadFromAssemblyPath(fullDllPath);
            MethodInfo? entryPoint = assembly.EntryPoint;
            if (entryPoint is null)
            {
                Console.Error.WriteLine($"[plugin-worker] Assembly has no entry point: {fullDllPath}");
                return 3;
            }

            ParameterInfo[] parameters = entryPoint.GetParameters();
            object?[]? invokeArgs = parameters.Length switch
            {
                0 => null,
                1 when parameters[0].ParameterType == typeof(string[]) => [workerArgs.ToArray()],
                _ => throw new InvalidOperationException(
                    $"Unsupported entry point signature: {entryPoint.DeclaringType?.FullName}.{entryPoint.Name}")
            };

            object? result = entryPoint.Invoke(null, invokeArgs);
            return UnwrapEntryPointResult(result);
        }
        catch (TargetInvocationException tie)
        {
            Exception real = tie.InnerException ?? tie;
            Console.Error.WriteLine($"[plugin-worker] Unhandled plugin exception: {real}");
            return 1;
        }
        catch (AggregateException ae)
        {
            Exception real = ae.Flatten().InnerExceptions.FirstOrDefault() ?? ae;
            Console.Error.WriteLine($"[plugin-worker] Unhandled async plugin exception: {real}");
            return 1;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[plugin-worker] Worker host failure: {ex}");
            return 1;
        }
    }

    private static int UnwrapEntryPointResult(object? result) => result switch
    {
        null => 0,
        int code => code,
        Task<int> intTask => intTask.GetAwaiter().GetResult(),
        Task voidTask => AwaitAndReturnZero(voidTask),
        _ => 0
    };

    private static int AwaitAndReturnZero(Task task)
    {
        task.GetAwaiter().GetResult();
        return 0;
    }

    private sealed class PluginWorkerLoadContext : AssemblyLoadContext
    {
        private readonly AssemblyDependencyResolver _resolver;

        public PluginWorkerLoadContext(string pluginAssemblyPath)
            : base(name: Path.GetFileNameWithoutExtension(pluginAssemblyPath), isCollectible: false)
        {
            _resolver = new AssemblyDependencyResolver(pluginAssemblyPath);
        }

        protected override Assembly? Load(AssemblyName assemblyName)
        {
            string? assemblyPath = _resolver.ResolveAssemblyToPath(assemblyName);
            if (!string.IsNullOrWhiteSpace(assemblyPath) && File.Exists(assemblyPath))
            {
                return LoadFromAssemblyPath(assemblyPath);
            }

            // Fall back to AssemblyLoadContext.Default for shared .NET 8 BCL & host runtime assemblies.
            return null;
        }

        protected override nint LoadUnmanagedDll(string unmanagedDllName)
        {
            string? libraryPath = _resolver.ResolveUnmanagedDllToPath(unmanagedDllName);
            if (!string.IsNullOrWhiteSpace(libraryPath) && File.Exists(libraryPath))
            {
                return LoadUnmanagedDllFromPath(libraryPath);
            }

            return 0;
        }
    }
}
