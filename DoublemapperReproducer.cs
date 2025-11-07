using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.CompilerServices;
using System.IO;
using System.Diagnostics;
using System.Linq;

namespace DoublemapperReproducer
{
    class Program
    {
        private static volatile bool _running = true;
        private static int _methodCounter = 0;
        private static List<Type> _generatedTypes = new List<Type>();
        
        static void Main(string[] args)
        {
            Console.WriteLine("Starting doublemapper leak reproducer...");
            Console.WriteLine("This will generate JIT code continuously to trigger memory leaks");
            Console.WriteLine("Press Ctrl+C to stop");
            
            Console.CancelKeyPress += (s, e) => { _running = false; e.Cancel = true; };

            // Start memory monitoring
            var memoryTask = Task.Run(MonitorMemory);

            // Start multiple threads to create JIT pressure
            var tasks = new List<Task>();
            for (int i = 0; i < Environment.ProcessorCount; i++)
            {
                tasks.Add(Task.Run(GenerateAndInvokeCode));
                tasks.Add(Task.Run(CreateGenericInstantiations));
                tasks.Add(Task.Run(ForceJitCompilation));
            }
            
            // Wait for shutdown
            while (_running)
            {
                Thread.Sleep(1000);
            }
            
            Console.WriteLine("Shutting down...");
            Task.WaitAll(tasks.ToArray(), TimeSpan.FromSeconds(5));
        }
        
        // Continuously generate and execute dynamic methods
        static void GenerateAndInvokeCode()
        {
            var assemblyName = new AssemblyName("DynamicAssembly");
            var assemblyBuilder = AssemblyBuilder.DefineDynamicAssembly(
                assemblyName, AssemblyBuilderAccess.Run);
            var moduleBuilder = assemblyBuilder.DefineDynamicModule("DynamicModule");
            
            while (_running)
            {
                try
                {
                    // Create a new type with dynamic methods
                    var typeBuilder = moduleBuilder.DefineType(
                        $"DynamicType_{Interlocked.Increment(ref _methodCounter)}", 
                        TypeAttributes.Public);
                    
                    // Create multiple methods to increase JIT code generation
                    for (int i = 0; i < 10; i++)
                    {
                        var methodBuilder = typeBuilder.DefineMethod(
                            $"Method_{i}",
                            MethodAttributes.Public | MethodAttributes.Static,
                            typeof(int),
                            new[] { typeof(int), typeof(int) });
                        
                        var il = methodBuilder.GetILGenerator();
                        
                        // Generate simple but valid IL code
                        il.Emit(OpCodes.Ldarg_0);  // load first arg
                        il.Emit(OpCodes.Ldarg_1);  // load second arg
                        il.Emit(OpCodes.Add);      // add them
                        il.Emit(OpCodes.Ldc_I4, i); // add method index for variation
                        il.Emit(OpCodes.Add);      // add method index
                        il.Emit(OpCodes.Ret);      // return result
                    }
                    
                    // Create the type and invoke methods
                    var dynamicType = typeBuilder.CreateType();
                    _generatedTypes.Add(dynamicType);
                    
                    // Invoke all methods to force JIT compilation
                    var methods = dynamicType.GetMethods(BindingFlags.Public | BindingFlags.Static);
                    foreach (var method in methods)
                    {
                        if (method.Name.StartsWith("Method_"))
                        {
                            method.Invoke(null, new object[] { 42, 24 });
                        }
                    }
                    
                    // Occasionally clear old types to simulate memory pressure
                    if (_generatedTypes.Count > 100)
                    {
                        _generatedTypes.RemoveRange(0, 50);
                        GC.Collect(2, GCCollectionMode.Forced);
                        GC.WaitForPendingFinalizers();
                    }
                    
                    Thread.Sleep(10);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error in GenerateAndInvokeCode: {ex.Message}");
                    Thread.Sleep(100);
                }
            }
        }
        
        // Create many generic type instantiations
        static void CreateGenericInstantiations()
        {
            while (_running)
            {
                try
                {
                    // Create various generic instantiations to stress type loading
                    var types = new[]
                    {
                        typeof(List<int>),
                        typeof(Dictionary<string, int>),
                        typeof(Dictionary<int, string>),
                        typeof(List<Dictionary<string, object>>),
                        typeof(Func<int, string, bool>),
                        typeof(Action<Dictionary<string, List<int>>>)
                    };
                    
                    foreach (var type in types)
                    {
                        // Force type loading and JIT compilation
                        object instance = null;
                        try
                        {
                            instance = Activator.CreateInstance(type);
                        }
                        catch
                        {
                            // Skip types that can't be instantiated (like Task<T>, delegates)
                            continue;
                        }
                        var methods = type.GetMethods();
                        
                        // Try to invoke some methods to trigger JIT
                        var methodsToProcess = methods.Length > 5 ? methods.Take(5) : methods;
                        foreach (var method in methodsToProcess)
                        {
                            try
                            {
                                if (method.GetParameters().Length == 0 && method.ReturnType != typeof(void))
                                {
                                    method.Invoke(instance, null);
                                }
                            }
                            catch { } // Ignore method invocation failures
                        }
                    }
                    
                    Thread.Sleep(50);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error in CreateGenericInstantiations: {ex.Message}");
                    Thread.Sleep(100);
                }
            }
        }
        
        // Force JIT compilation of many methods
        static void ForceJitCompilation()
        {
            while (_running)
            {
                try
                {
                    // Get random types from currently loaded assemblies
                    var assemblies = AppDomain.CurrentDomain.GetAssemblies();
                    var random = new Random();
                    
                    var assembliesToProcess = assemblies.Length > 3 ? assemblies.Take(3) : assemblies;
                    foreach (var assembly in assembliesToProcess)
                    {
                        try
                        {
                            var types = assembly.GetTypes().Where(t => t.IsPublic).Take(10);
                            foreach (var type in types)
                            {
                                var methods = type.GetMethods(BindingFlags.Public | BindingFlags.Static)
                                                 .Where(m => m.GetParameters().Length <= 2)
                                                 .Take(5);
                                
                                foreach (var method in methods)
                                {
                                    try
                                    {
                                        // Force JIT compilation by calling RuntimeHelpers.PrepareMethod
                                        RuntimeHelpers.PrepareMethod(method.MethodHandle);
                                    }
                                    catch { } // Ignore preparation failures
                                }
                            }
                        }
                        catch { } // Ignore type loading failures
                    }
                    
                    Thread.Sleep(100);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error in ForceJitCompilation: {ex.Message}");
                    Thread.Sleep(200);
                }
            }
        }
        
        // Monitor memory usage and report doublemapper entries
        static void MonitorMemory()
        {
            int lastDoublemapperCount = 0;
            
            while (_running)
            {
                try
                {
                    var process = Process.GetCurrentProcess();
                    var workingSet = process.WorkingSet64 / (1024 * 1024); // MB
                    var virtualMemory = process.VirtualMemorySize64 / (1024 * 1024); // MB
                    
                    // Try to count doublemapper entries (Linux only)
                    int doublemapperCount = 0;
                    if (File.Exists($"/proc/{process.Id}/maps"))
                    {
                        var maps = File.ReadAllText($"/proc/{process.Id}/maps");
                        var lines = maps.Split('\n');
                        doublemapperCount = lines.Where(line => line.Contains("/memfd:doublemapper")).Count();
                    }
                    
                    Console.WriteLine($"Memory: Working={workingSet}MB, Virtual={virtualMemory}MB, " +
                                    $"Types={_generatedTypes.Count}, Methods={_methodCounter}, " +
                                    $"Doublemappers={doublemapperCount}");
                    
                    if (doublemapperCount > lastDoublemapperCount + 50)
                    {
                        Console.WriteLine($"WARNING: Doublemapper entries increased by {doublemapperCount - lastDoublemapperCount}!");
                        lastDoublemapperCount = doublemapperCount;
                    }
                    
                    Thread.Sleep(5000);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error monitoring memory: {ex.Message}");
                    Thread.Sleep(5000);
                }
            }
        }
        static void MonitorMemoryDetailed()
        {
            while (_running)
            {
                try
                {
                    var process = Process.GetCurrentProcess();
                    
                    // Read detailed memory breakdown from /proc/self/status
                    if (File.Exists("/proc/self/status"))
                    {
                        var status = File.ReadAllText("/proc/self/status");
                        var lines = status.Split('\n');
                        
                        foreach (var line in lines)
                        {
                            if (line.StartsWith("VmSize:") || 
                                line.StartsWith("VmRSS:") || 
                                line.StartsWith("VmData:") ||
                                line.StartsWith("VmStk:") ||
                                line.StartsWith("VmExe:"))
                            {
                                Console.WriteLine($"  {line}");
                            }
                        }
                    }
                    
                    // Force more aggressive cleanup
                    if (_generatedTypes.Count > 20)  // Much more aggressive
                    {
                        _generatedTypes.Clear();
                        for (int i = 0; i < 3; i++)
                        {
                            GC.Collect();
                            GC.WaitForPendingFinalizers();
                        }
                    }
                    
                    Thread.Sleep(2000);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error in detailed monitoring: {ex.Message}");
                }
            }
        }
    }
}