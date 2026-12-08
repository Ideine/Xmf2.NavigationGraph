using System;
using AndroidX.Fragment.App;
using Xmf2.NavigationGraph.Core.Interfaces;
using Xmf2.NavigationGraph.Droid.Interfaces;
using Xmf2.NavigationGraph.Droid.Operations;

namespace Xmf2.NavigationGraph.Droid.InnerStacks
{
	internal class FragmentInnerStack<TViewModel> : InnerStack<TViewModel>, IFragmentInnerStack where TViewModel : IViewModel
	{
		private readonly Func<Fragment> _creator;
		private readonly string _screenRoute;

		public ActivityInnerStack<TViewModel> FragmentHost { get; }

		public Fragment Fragment { get; internal set; }

		public string FragmentTag { get; }

		public bool IsFragmentDisposed => Fragment.Handle == IntPtr.Zero;

		public FragmentInnerStack(NavigationStack<TViewModel> navigationStack, ActivityInnerStack<TViewModel> fragmentHost, Func<Fragment> creator, string screenRoute) : base(navigationStack)
		{
			FragmentHost = fragmentHost;
			_creator = creator;
			_screenRoute = screenRoute;
			Fragment = CreateFragment();
			FragmentTag = $"{Fragment.GetType().Name}+{Guid.NewGuid():N}";
		}

		public void RecreateFragment()
		{
			Fragment = CreateFragment();
		}

		private Fragment CreateFragment()
		{
			Fragment fragment = _creator();
			if (fragment is IScreenView screenView)
			{
				screenView.ScreenRoute = _screenRoute;
			}

			return fragment;
		}

		public override int Count => 1;

		public override PopOperation AsPopOperation() => FragmentHost.AsSpecificPopOperation(this);

		public override PopOperation AsSpecificPopOperation(InnerStack<TViewModel> child)
		{
			throw new InvalidOperationException("Operation not supported, fragment can not have children");
		}

		public override PopOperation AsSpecificPopOperation(int count)
		{
			throw new InvalidOperationException("Operation not supported, fragment can not have children");
		}
	}
}