using System;
using AndroidX.Fragment.App;

namespace Xmf2.NavigationGraph.Droid.Interfaces
{
	//once the fragment manager destroys a fragment, Fragment.initState() resets IsRemoving, IsDetached and its lifecycle: only OnDestroy tells a destroyed instance from a new one
	internal interface IDestroyTrackingFragment
	{
		bool IsDestroyed { get; }
	}

	internal static class FragmentDestruction
	{
		internal static bool IsDestroyed(this Fragment fragment) => fragment.Handle == IntPtr.Zero || fragment is IDestroyTrackingFragment { IsDestroyed: true };
	}
}
