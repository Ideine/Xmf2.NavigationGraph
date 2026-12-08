using System;
using Android.OS;
using Android.Runtime;
using AndroidX.Fragment.App;
using Xmf2.NavigationGraph.Core.Interfaces;
using Xmf2.NavigationGraph.Droid.Interfaces;

namespace Xmf2.NavigationGraph.Droid.Bases
{
	public abstract class BaseDialogFragment<TViewModel> : DialogFragment, IScreenView where TViewModel : class, IViewModel
	{
		private const string VIEWMODEL_ROUTE = nameof(VIEWMODEL_ROUTE);

		protected abstract IViewModelLocatorService<TViewModel> ViewModelLocatorService { get; }

		public string ScreenRoute { get; set; }

		protected virtual TViewModel ViewModel { get; set; }

		public BaseDialogFragment() { }

		protected BaseDialogFragment(IntPtr javaReference, JniHandleOwnership transfer) : base(javaReference, transfer) { }

		public override void OnSaveInstanceState(Bundle outState)
		{
			outState.PutString(VIEWMODEL_ROUTE, ScreenRoute);
			base.OnSaveInstanceState(outState);
		}

		public override void OnCreate(Bundle savedInstanceState)
		{
			base.OnCreate(savedInstanceState);

			if (string.IsNullOrEmpty(ScreenRoute) && savedInstanceState != null)
			{
				ScreenRoute = savedInstanceState.GetString(VIEWMODEL_ROUTE);
			}

			ViewModel = ViewModelLocatorService.GetViewModel(ScreenRoute);
			if (ViewModel == null)
			{
				DismissAllowingStateLoss();
			}
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				ViewModel = null;
			}

			base.Dispose(disposing);
		}
	}
}