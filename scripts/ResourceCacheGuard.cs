using System;
using System.Runtime;
using Godot;

/// <summary>
/// Works around a Godot .NET race (godotengine/godot#83762). When a cached resource's C# wrapper is its last
/// owner, the GC can collect the wrapper before its finalizer releases the native resource. A load that depends
/// on that resource inside this window revives it from the <c>ResourceCache</c> without a managed instance: C#
/// reads it as null (an exported resource comes back empty) and debug builds abort once the finalizer runs.
/// Settling runs those finalizers so dead resources leave the cache before a load can revive them.
/// </summary>
public static class ResourceCacheGuard
{
	private const int MaxPasses = 8;
	/// <summary>Allocation the startup scene's load may make without a collection; a larger load collects as usual.</summary>
	private const long StartupBudget = 192L * 1024 * 1024;
	private static bool _holdingStartup;

	/// <summary>
	/// Suspends collections while the engine loads the startup scene. No load boundary precedes that load, so
	/// <see cref="Settle"/> cannot protect it, and a collection in its middle can revive a dependency it already loaded.
	/// Called before the startup scene loads; <see cref="EndStartup"/> resumes collections.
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
	/// inner dependency cannot be collected and revived mid-load (godotengine/godot#83762).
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

	/// <summary>Starts a no-GC region of <see cref="StartupBudget"/>; returns whether it started.</summary>
	private static bool TrySuspendCollections(string what)
	{
		try { return GC.TryStartNoGCRegion(StartupBudget); }
		catch (Exception error) when (error is ArgumentOutOfRangeException or InvalidOperationException or NotImplementedException)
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
		// Freeing one resource can leave another owned only by its unreachable wrapper, so repeat until a pass
		// frees no cached resource.
		double cached = Performance.GetMonitor(Performance.Monitor.ObjectResourceCount);
		for (int pass = 0; pass < MaxPasses; pass++)
		{
			GC.Collect();
			GC.WaitForPendingFinalizers();
			double remaining = Performance.GetMonitor(Performance.Monitor.ObjectResourceCount);
			if (remaining >= cached) return;
			cached = remaining;
		}
	}
}