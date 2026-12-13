using System;
using System.Runtime;
using Godot;

/// <summary>
/// Works around a Godot .NET race (godotengine/godot#83762). When a cached resource's C# wrapper is its last
/// owner, the GC can collect the wrapper before its finalizer releases the native resource. A load that depends
/// on that resource inside this window revives it from the <c>ResourceCache</c> without a managed instance: C#
/// reads it as null (an exported resource comes back empty) and debug builds abort once the finalizer runs.
/// Settling runs those finalizers so dead resources leave the cache before a load can revive them.
/// <para>
/// The race lives in Godot's GC-handle bookkeeping, so every runtime has it; they differ in how a load can be held off.
/// Desktop builds run on CoreCLR, which suspends collections for a load inside a no-GC region. Android exports run on
/// Mono, which has no no-GC region (<c>GC.TryStartNoGCRegion</c> throws <see cref="NotImplementedException"/>) and no
/// other managed way to defer a collection, since its latency mode is fixed too. There loads are protected only by the
/// settle before them: a collection that falls inside a load can still revive a resource the load already used.
/// </para>
/// </summary>
public static class ResourceCacheGuard
{
	/// <summary>Bounds a settle; freeing a scene can take more than eight passes, each one level of a chain of owners.</summary>
	private const int MaxPasses = 16;
	/// <summary>Allocation the startup scene's load may make without a collection; a larger load collects as usual.</summary>
	private const long StartupBudget = 192L * 1024 * 1024;
	private static bool _holdingStartup;
	/// <summary>
	/// Whether the runtime has no-GC regions. The first attempt that finds them unimplemented (Mono) clears it, so later
	/// loads skip the attempt without a warning on every scene change.
	/// </summary>
	private static bool _canSuspendCollections = true;

	/// <summary>
	/// Suspends collections while the engine loads the startup scene. No load boundary precedes that load, so
	/// <see cref="Settle"/> cannot protect it, and a collection in its middle can revive a dependency it already loaded.
	/// Called before the startup scene loads; <see cref="EndStartup"/> resumes collections. Does nothing on Mono.
	/// </summary>
	public static void BeginStartup() => _holdingStartup = TrySuspendCollections("Startup load");

	/// <summary>Resumes collections after the startup scene loaded and settles what the load left behind.</summary>
	public static void EndStartup()
	{
		if (!_holdingStartup) return;
		_holdingStartup = false;
		ResumeCollections();
		Settle();
	}

	/// <summary>
	/// Settles any previously collected wrappers and suspends GC for the duration of <paramref name="load"/> so an
	/// inner dependency cannot be collected and revived mid-load (godotengine/godot#83762). On Mono only the settle runs.
	/// </summary>
	public static T LoadProtected<T>(Func<T> load)
	{
		Settle();
		// Inside the startup region already: that region protects this load too and outlives it.
		bool entered = GCSettings.LatencyMode != GCLatencyMode.NoGCRegion && TrySuspendCollections("Protected load");
		try
		{
			return load();
		}
		finally
		{
			if (entered) ResumeCollections();
		}
	}

	/// <summary>
	/// Starts a no-GC region of <see cref="StartupBudget"/>; returns whether it started. Starting the region runs a full
	/// collection of its own, so this waits for the finalizers it queued: left running, they release wrappers while the
	/// load revives their resources from the cache, the very race the region holds off. On Mono it returns false without a
	/// warning: that runtime cannot suspend collections at all (see the class remarks).
	/// </summary>
	private static bool TrySuspendCollections(string what)
	{
		if (!_canSuspendCollections) return false;
		try
		{
			if (!GC.TryStartNoGCRegion(StartupBudget)) return false;
			GC.WaitForPendingFinalizers();
			return true;
		}
		catch (NotImplementedException)
		{
			_canSuspendCollections = false;
			return false;
		}
		catch (Exception error) when (error is ArgumentOutOfRangeException or InvalidOperationException)
		{
			GD.PushWarning($"{what} runs with collections: {error.Message}");
			return false;
		}
	}

	/// <summary>Ends the no-GC region, unless an allocation beyond the budget already ended it with a collection.</summary>
	private static void ResumeCollections()
	{
		if (GCSettings.LatencyMode == GCLatencyMode.NoGCRegion) GC.EndNoGCRegion();
	}

	/// <summary>
	/// Collects unreachable wrappers and waits for their finalizers. Blocking, so call it at load boundaries
	/// such as floor generation, never per frame.
	/// </summary>
	public static void Settle()
	{
		// Freeing one object can leave a resource owned only by its unreachable wrapper, so repeat until a pass frees
		// no object at all. Counting resources alone stopped too early: a freed reference that is not a resource, such
		// as a tween or a scene state, releases the resources it held without lowering the resource count.
		double live = Performance.GetMonitor(Performance.Monitor.ObjectCount);
		for (int pass = 0; pass < MaxPasses; pass++)
		{
			GC.Collect();
			GC.WaitForPendingFinalizers();
			double remaining = Performance.GetMonitor(Performance.Monitor.ObjectCount);
			if (remaining >= live) return;
			live = remaining;
		}
	}
}