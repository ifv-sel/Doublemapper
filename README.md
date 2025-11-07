# Doublemapper Leak Reproducer

This C# program reproduces the `/memfd:doublemapper` memory leaks.

## How to Build and Run

```bash
# Build the program
dotnet build

# Run normally (will likely show leaks)
dotnet run

# Run with workarounds
export DOTNET_TieredCompilation=0
export DOTNET_JitMinOpts=1
export DOTNET_gcServer=0
export DOTNET_ReadyToRun=0
export DOTNET_EnableWriteXorExecute=0
dotnet run
```

## What It Does

1. **Dynamic Code Generation**: Creates hundreds of dynamic types and methods using `System.Reflection.Emit`
2. **Generic Type Instantiation**: Forces creation of many generic type combinations
3. **JIT Compilation Pressure**: Uses `RuntimeHelpers.PrepareMethod` to force JIT compilation
4. **Memory Monitoring**: Tracks `/proc/PID/maps` to count doublemapper entries

## Expected Behavior

**Without workarounds**: You should see:
- Steadily increasing doublemapper count
- Growing virtual memory usage
- Some errors are normal (types that can't be instantiated)
- Eventually crashes or memory exhaustion

**With workarounds**: Should show:
- Stable or slowly growing doublemapper count
- More controlled memory usage
- Better stability
- Fewer overall errors

## Normal Errors

These errors are expected and help stress the system:
- "No parameterless constructor" - Some types can't be created with `Activator.CreateInstance`
- "Exception has been thrown by the target" - Dynamic method invocation failures
- The program continues running and generating JIT pressure despite these errors

## Testing on embedded platform

Copy to your device and run:
```bash
scp -r bin/Release/net8.0/linux-arm/publish/* 192.168.1.40:/reproducer
ssh root@169.254.188.75
/reproducer/DoublemapperReproducer
```

## Memory Monitor

Check out [watch_doublemapper.py](watch_doublemapper.py) for watching the Doublemapper's impact on memory.
