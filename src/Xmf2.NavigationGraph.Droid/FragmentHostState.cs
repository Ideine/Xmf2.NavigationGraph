using System;
using System.Collections.Generic;
using System.Linq;

namespace Xmf2.NavigationGraph.Droid
{
	internal sealed class FragmentHostState<TFragment>
	{
		private readonly List<TFragment> _deferredPops = new();
		private readonly List<TFragment> _deferredPushes = new();
		private readonly List<TFragment> _removedSinceSave = new();

		public IReadOnlyList<TFragment> DeferredPops => _deferredPops;

		public IReadOnlyList<TFragment> DeferredPushes => _deferredPushes;

		public IReadOnlyList<TFragment> RemovedSinceSave => _removedSinceSave;

		public bool HasDeferredOperations => _deferredPops.Count > 0 || _deferredPushes.Count > 0;

		public void DeferPops(IEnumerable<TFragment> fragments) => _deferredPops.AddRange(fragments);

		public void DeferPushes(IEnumerable<TFragment> fragments) => _deferredPushes.AddRange(fragments);

		public void Removed(TFragment fragment) => _removedSinceSave.Add(fragment);

		public void StateSaved() => _removedSinceSave.Clear();

		public List<TFragment> TakePopped()
		{
			List<TFragment> popped = _deferredPops.Concat(_removedSinceSave).ToList();
			_deferredPops.Clear();
			_removedSinceSave.Clear();
			return popped;
		}

		public List<TFragment> TakeDeferredPushes()
		{
			List<TFragment> pushed = _deferredPushes.ToList();
			_deferredPushes.Clear();
			return pushed;
		}

		public void Clear()
		{
			_deferredPops.Clear();
			_deferredPushes.Clear();
			_removedSinceSave.Clear();
		}
	}

	internal enum HostCallback
	{
		Created,
		Recreated,
		PreStarted,
		Resumed,
		SaveInstanceState
	}

	internal enum HostSynchronization
	{
		None,
		AfterRecreation,
		IfDeferred,
		ForgetRemovals
	}

	//the activity lifecycle callbacks of the library synchronize any host; a BaseFragmentActivity does it from its own OnCreate, OnRestart, OnResume and OnSaveInstanceState
	internal static class HostCallbacks
	{
		internal static HostSynchronization Synchronization(HostCallback callback, bool synchronizesItself)
		{
			if (synchronizesItself)
			{
				return HostSynchronization.None;
			}

			return callback switch
			{
				HostCallback.Recreated => HostSynchronization.AfterRecreation,
				HostCallback.PreStarted or HostCallback.Resumed => HostSynchronization.IfDeferred,
				HostCallback.SaveInstanceState => HostSynchronization.ForgetRemovals,
				_ => HostSynchronization.None
			};
		}
	}

	//the key NavigationGraph puts in the intent of every activity it starts designates its stack, for the recreated activity too
	internal sealed class FragmentHostRegistry<THost> where THost : class
	{
		//weak: an app that drops its presenter to build another one must not keep the old stacks alive
		private readonly Dictionary<string, WeakReference<THost>> _hosts = new();

		public int Count => _hosts.Count;

		public string Register(THost host)
		{
			foreach (string collected in _hosts.Where(x => !x.Value.TryGetTarget(out _)).Select(x => x.Key).ToList())
			{
				_hosts.Remove(collected);
			}

			string key = $"{typeof(THost).Name}+{Guid.NewGuid():N}";
			_hosts.Add(key, new WeakReference<THost>(host));
			return key;
		}

		public void Unregister(string key)
		{
			if (key != null)
			{
				_hosts.Remove(key);
			}
		}

		public THost Find(string activityKey)
		{
			return activityKey != null && _hosts.TryGetValue(activityKey, out WeakReference<THost> reference) && reference.TryGetTarget(out THost host) ? host : null;
		}

		public bool Hosts(string activityKey, THost host) => host != null && Find(activityKey) == host;
	}
}
