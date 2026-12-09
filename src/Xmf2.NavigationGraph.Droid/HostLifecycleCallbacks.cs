using System;
using Android.App;
using Android.OS;

namespace Xmf2.NavigationGraph.Droid
{
	internal sealed class HostLifecycleCallbacks : Java.Lang.Object, Application.IActivityLifecycleCallbacks
	{
		private readonly Action<Activity, HostCallback> _onCallback;

		public HostLifecycleCallbacks(Action<Activity, HostCallback> onCallback)
		{
			_onCallback = onCallback;
		}

		public void OnActivityCreated(Activity activity, Bundle savedInstanceState) => _onCallback(activity, savedInstanceState == null ? HostCallback.Created : HostCallback.Recreated);

		//API 29+, before onStart runs the pending transactions like OnRestart; below, onActivityResumed applies them, still before the first frame
		public void OnActivityPreStarted(Activity activity) => _onCallback(activity, HostCallback.PreStarted);

		public void OnActivityResumed(Activity activity) => _onCallback(activity, HostCallback.Resumed);

		public void OnActivitySaveInstanceState(Activity activity, Bundle outState) => _onCallback(activity, HostCallback.SaveInstanceState);

		public void OnActivityStarted(Activity activity) { }

		public void OnActivityPaused(Activity activity) { }

		public void OnActivityStopped(Activity activity) { }

		public void OnActivityDestroyed(Activity activity) { }
	}
}
