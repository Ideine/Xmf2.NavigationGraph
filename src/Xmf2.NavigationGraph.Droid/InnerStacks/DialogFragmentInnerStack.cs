using System;
using AndroidX.Fragment.App;
using Xmf2.NavigationGraph.Core.Interfaces;
using Xmf2.NavigationGraph.Droid.Interfaces;
using Xmf2.NavigationGraph.Droid.Operations;

namespace Xmf2.NavigationGraph.Droid.InnerStacks
{
	internal class DialogFragmentInnerStack<TViewModel> : InnerStack<TViewModel>, IFragmentInnerStack where TViewModel : IViewModel
	{
		private readonly Func<DialogFragment> _creator;
		private readonly string _screenRoute;

		public ActivityInnerStack<TViewModel> FragmentHost { get; }

		public DialogFragment Fragment { get; private set; }
		Fragment IFragmentInnerStack.Fragment => Fragment;

		public string FragmentTag { get; }

		public bool IsFragmentDestroyed => Fragment.IsDestroyed();

		public DialogFragmentInnerStack(NavigationStack<TViewModel> navigationStack, ActivityInnerStack<TViewModel> fragmentHost, Func<DialogFragment> creator, string screenRoute) : base(navigationStack)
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

		private DialogFragment CreateFragment()
		{
			DialogFragment fragment = _creator();
			if (fragment is IScreenView screenView)
			{
				screenView.ScreenRoute = _screenRoute;
			}

			return fragment;
		}

		public override int Count => 1;

		public override PopOperation AsPopOperation()
		{
			return new FragmentPopOperation<TViewModel>(FragmentHost)
			{
				FragmentStacksToPop =
				{
					this
				}
			};
		}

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