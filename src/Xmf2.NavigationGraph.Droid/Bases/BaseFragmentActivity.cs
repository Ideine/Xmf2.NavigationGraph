using System;
using Android.OS;
using Android.Runtime;
using AndroidX.AppCompat.App;
using Xmf2.NavigationGraph.Core.Interfaces;
using Xmf2.NavigationGraph.Droid.Interfaces;

namespace Xmf2.NavigationGraph.Droid.Bases
{
	public abstract class BaseFragmentActivity<TViewModel> : AppCompatActivity, IFragmentActivity where TViewModel : IViewModel
	{
		private const string SAVE = nameof(SAVE);

		public abstract int FragmentContainerId { get; }

		public BaseFragmentActivity() { }

		protected BaseFragmentActivity(IntPtr javaReference, JniHandleOwnership transfer) : base(javaReference, transfer) { }

		protected override void OnCreate(Bundle savedInstanceState)
		{
			base.OnCreate(savedInstanceState);
			if (!savedInstanceState?.ContainsKey(SAVE) ?? true)
			{
				if (Intent?.Extras?.ContainsKey(NavigationConstants.FRAGMENT_START_PARAMETER_CODE) ?? false)
				{
					string navigationKey = Intent.Extras.GetString(NavigationConstants.FRAGMENT_START_PARAMETER_CODE);
					IDeferredNavigationAction deferredNavigationAction = NavigationParameterContainer<TViewModel>.GetDeferredNavigationAction(navigationKey);
					deferredNavigationAction.Execute(this);
				}
			}
			else
			{
				NavigationStack<TViewModel>.Synchronize(this);
			}
		}

		//runs before onStart executes the pending transactions: the host is put back in line with its stack before it is displayed again
		protected override void OnRestart()
		{
			base.OnRestart();
			NavigationStack<TViewModel>.Synchronize(this);
		}

		protected override void OnSaveInstanceState(Bundle outState)
		{
			outState.PutBoolean(SAVE, true);
			base.OnSaveInstanceState(outState);
			NavigationStack<TViewModel>.StateSaved(this);
		}
	}
}