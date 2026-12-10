using System;
using System.Collections.Generic;
using System.Linq;
using AndroidX.AppCompat.App;
using AndroidX.Fragment.App;
using Xmf2.NavigationGraph.Core.Interfaces;
using Xmf2.NavigationGraph.Droid.Bases;
using Xmf2.NavigationGraph.Droid.Factories;
using Xmf2.NavigationGraph.Droid.InnerStacks;
using Xmf2.NavigationGraph.Droid.Interfaces;
using Xmf2.NavigationGraph.Droid.Operations;
#if NET7_0_OR_GREATER
using Microsoft.Maui.ApplicationModel;

#else
using Plugin.CurrentActivity;
#endif

namespace Xmf2.NavigationGraph.Droid
{
	internal class NavigationStack<TViewModel> where TViewModel : IViewModel
	{
		private static bool _lifecycleCallbacksRegistered;

		private readonly IViewModelLocatorService<TViewModel> _viewModelLocatorService;
		private readonly List<InnerStack<TViewModel>> _innerStacks = new();

		public NavigationStack(IViewModelLocatorService<TViewModel> viewModelLocatorService)
		{
			_viewModelLocatorService = viewModelLocatorService;
		}

		private InnerStack<TViewModel> Top => _innerStacks[^1];

		private T FindFirstOfType<T>() where T : InnerStack<TViewModel>
		{
			for (int index = _innerStacks.Count - 1 ; index >= 0 ; index--)
			{
				InnerStack<TViewModel> stack = _innerStacks[index];
				if (stack is T result)
				{
					return result;
				}
			}

			return null;
		}

		internal void ApplyActions(int popsCount, List<PushInformation<TViewModel>> pushesInformation)
		{
			List<PopOperation> pops = Pop(popsCount);
			List<PushOperation> pushes = Push(pushesInformation);
			MergedPopPushOperation mergedOp = null;

			if (pops.Count > 0 && pushes.Count > 0 && TryMerge(pops[^1], pushes[0], out mergedOp))
			{
				pops.RemoveAt(pops.Count - 1);
				pushes.RemoveAt(0);
			}

#if NET7_0_OR_GREATER
			var activity = Platform.CurrentActivity;
#else
			var activity = CrossCurrentActivity.Current.Activity;
#endif

			RegisterLifecycleCallbacks(activity);

			foreach (PopOperation pop in pops)
			{
				pop.Execute(activity);
			}

			mergedOp?.Execute(activity);

			foreach (PushOperation push in pushes)
			{
				push.Execute(activity);
			}

			Console.WriteLine("apply actions");
		}

		private List<PopOperation> Pop(int popCount)
		{
			if (popCount == 0 || _innerStacks.Count == 0)
			{
				return new List<PopOperation>();
			}

			List<PopOperation> popOperations = new();

			int lastInnerStackPopIndex = _innerStacks.Count;
			for (int i = _innerStacks.Count - 1 ; i >= 0 ; i--)
			{
				var item = _innerStacks[i];
				if (item.Count <= popCount)
				{
					popCount -= item.Count;
					popOperations.Add(item.AsPopOperation());
					lastInnerStackPopIndex = i;
				}
				else
				{
					break;
				}
			}

			if (lastInnerStackPopIndex < _innerStacks.Count)
			{
				_innerStacks.RemoveRange(lastInnerStackPopIndex, _innerStacks.Count - lastInnerStackPopIndex);
			}

			if (popCount > 0)
			{
				if (_innerStacks.Count == 0)
				{
					throw new InvalidOperationException("Trying to close more views than existing");
				}

				popOperations.Add(_innerStacks[^1].AsSpecificPopOperation(popCount));
			}

			//simplify list of pop operations
			int insertIndex = 0;
			for (int i = 1 ; i < popOperations.Count ; i++)
			{
				if (TryMerge(popOperations[insertIndex], popOperations[i], out PopOperation op))
				{
					popOperations[insertIndex] = op;
				}
				else
				{
					insertIndex++;
					if (insertIndex != i)
					{
						popOperations[insertIndex] = popOperations[i];
					}
				}
			}

			if (insertIndex != popOperations.Count - 1)
			{
				int firstIndexToRemove = insertIndex + 1;
				popOperations.RemoveRange(firstIndexToRemove, popOperations.Count - firstIndexToRemove);
			}

			return popOperations;
		}

		private List<PushOperation> Push(List<PushInformation<TViewModel>> pushInformationList)
		{
			List<PushOperation> pushOperations = new List<PushOperation>();
			InnerStack<TViewModel> top = null;
			if (_innerStacks.Count > 0)
			{
				top = _innerStacks[^1];
			}

			foreach (var pushInformation in pushInformationList)
			{
				if (pushInformation.Factory is ActivityViewFactory activityViewFactory)
				{
					var activityInnerStack = new ActivityInnerStack<TViewModel>(this, activityViewFactory.ActivityType, activityIsOnlyAFragmentContainer: false, shouldClearHistory: activityViewFactory.ShouldClearHistory);
					pushOperations.Add(new ActivityPushOperation<TViewModel>(activityInnerStack, pushInformation.Instance.ViewModelInstance));
					top = activityInnerStack;
					_innerStacks.Add(top);
				}
				else if (pushInformation.Factory is DialogFragmentViewFactory dialogFragmentViewFactory)
				{
					var host = top.GetActivityInnerStack();
					if (host == null)
					{
						//need to push the activity first
						var activityInnerStack = new ActivityInnerStack<TViewModel>(this, dialogFragmentViewFactory.HostActivityType, activityIsOnlyAFragmentContainer: true, shouldClearHistory: dialogFragmentViewFactory.ShouldClearHistory);
						pushOperations.Add(new ActivityPushOperation<TViewModel>(activityInnerStack, viewModel: null));
						top = host = activityInnerStack;
						_innerStacks.Add(top);
					}

					var dialogFragmentInnerStack = new DialogFragmentInnerStack<TViewModel>(this, host, dialogFragmentViewFactory.Creator, pushInformation.Instance.ToString());

					//we set screeninformation to the fragment can retrieve its viewmodel
					if (dialogFragmentInnerStack.Fragment is IScreenView)
					{
						_viewModelLocatorService.AddViewModel(pushInformation.Instance.ToString(), pushInformation.Instance.ViewModelInstance);
					}

					pushOperations.Add(new FragmentPushOperation<TViewModel>(host)
					{
						FragmentStacksToPush =
						{
							dialogFragmentInnerStack
						}
					});
					top = dialogFragmentInnerStack;
					_innerStacks.Add(top);
				}
				else if (pushInformation.Factory is FragmentViewFactory fragmentViewFactory)
				{
					ActivityInnerStack<TViewModel> activityHost = top.GetActivityInnerStack();
					if (activityHost == null)
					{
						//need to push the activity first
						var activityInnerStack = new ActivityInnerStack<TViewModel>(this, fragmentViewFactory.HostActivityType, activityIsOnlyAFragmentContainer: true, shouldClearHistory: fragmentViewFactory.ShouldClearHistory);
						pushOperations.Add(new ActivityPushOperation<TViewModel>(activityInnerStack, viewModel: null));
						top = activityHost = activityInnerStack;
						_innerStacks.Add(top);
					}

					var fragmentInnerStack = new FragmentInnerStack<TViewModel>(this, activityHost, fragmentViewFactory.Creator, pushInformation.Instance.ToString());

					//we set screeninformation to the fragment can retrieve its viewmodel
					if (fragmentInnerStack.Fragment is IScreenView)
					{
						_viewModelLocatorService.AddViewModel(pushInformation.Instance.ToString(), pushInformation.Instance.ViewModelInstance);
					}

					pushOperations.Add(new FragmentPushOperation<TViewModel>(activityHost)
					{
						FragmentStacksToPush =
						{
							fragmentInnerStack
						}
					});
					activityHost.FragmentStack.Add(fragmentInnerStack);
				}
				else
				{
					throw new InvalidOperationException("This kind of factory is not supported...");
				}
			}

			//simplify list of pop operations
			int insertIndex = 0;
			for (int i = 1 ; i < pushOperations.Count ; i++)
			{
				if (TryMerge(pushOperations[insertIndex], pushOperations[i], out PushOperation op))
				{
					pushOperations[insertIndex] = op;
				}
				else
				{
					insertIndex++;
					if (insertIndex != i)
					{
						pushOperations[insertIndex] = pushOperations[i];
					}
				}
			}

			if (insertIndex < pushOperations.Count - 1)
			{
				int firstIndexToRemove = insertIndex + 1;
				pushOperations.RemoveRange(firstIndexToRemove, pushOperations.Count - firstIndexToRemove);
			}

			return pushOperations;
		}

		private static bool TryMerge(PopOperation op1, PopOperation op2, out PopOperation res)
		{
			if (op1 is FragmentPopOperation<TViewModel> fragmentPopOperation)
			{
				if (op2 is FragmentPopOperation<TViewModel> fragmentPopOperation2)
				{
					if (fragmentPopOperation.HostStack == fragmentPopOperation2.HostStack)
					{
						fragmentPopOperation.FragmentStacksToPop.AddRange(fragmentPopOperation2.FragmentStacksToPop);
						res = fragmentPopOperation;
						return true;
					}
				}
				else if (op2 is ActivityPopOperation<TViewModel> finishActivityPopOperation)
				{
					if (fragmentPopOperation.HostStack == finishActivityPopOperation.ActivityStack)
					{
						// avoid popping fragment if activity will be stopped anyway
						res = finishActivityPopOperation;
						return true;
					}
				}
			}

			res = null;
			return false;
		}

		private static bool TryMerge(PushOperation op1, PushOperation op2, out PushOperation res)
		{
			if (op1 is ActivityPushOperation<TViewModel> startActivityPushOperation)
			{
				if (op2 is FragmentPushOperation<TViewModel> showFragmentPushOperation)
				{
					if (startActivityPushOperation.ActivityStack == showFragmentPushOperation.HostStack)
					{
						//merge show fragment in start activity
						startActivityPushOperation.FragmentStacksToPush.AddRange(showFragmentPushOperation.FragmentStacksToPush);
						res = startActivityPushOperation;
						return true;
					}
				}
			}
			else if (op1 is FragmentPushOperation<TViewModel> showFragmentPushOperation1 && op2 is FragmentPushOperation<TViewModel> showFragmentPushOperation2)
			{
				if (showFragmentPushOperation1.HostStack == showFragmentPushOperation2.HostStack)
				{
					showFragmentPushOperation1.FragmentStacksToPush.AddRange(showFragmentPushOperation2.FragmentStacksToPush);
					res = showFragmentPushOperation1;
					return true;
				}
			}

			res = null;
			return false;
		}

		private bool TryMerge(PopOperation popOp, PushOperation pushOp, out MergedPopPushOperation res)
		{
			if (popOp is FragmentPopOperation<TViewModel> fragmentPopOperation && pushOp is FragmentPushOperation<TViewModel> fragmentPushOperation)
			{
				if (fragmentPopOperation.HostStack == fragmentPushOperation.HostStack)
				{
					res = new MergedFragmentPopPushOperation<TViewModel>(fragmentPopOperation.HostStack, fragmentPopOperation.FragmentStacksToPop, fragmentPushOperation.FragmentStacksToPush);
					return true;
				}
			}

			if (popOp is ActivityPopOperation<TViewModel> activityPopOperation && pushOp is ActivityPushOperation<TViewModel> activityPushOperation)
			{
				res = new MergedActivityPopPushOperation<TViewModel>(activityPopOperation, activityPushOperation);
				return true;
			}

			res = null;
			return false;
		}

		internal static void UpdateFragments(NavigationStack<TViewModel> navigationStack, AppCompatActivity appCompatActivity, List<IFragmentInnerStack> fragmentsToPop, List<IFragmentInnerStack> fragmentsToPush, IFragmentActivity fragmentActivity)
		{
			FragmentManager fragmentManager = appCompatActivity.SupportFragmentManager;

			var dialogFragmentToPush = fragmentsToPush?.Where(x => x is DialogFragmentInnerStack<TViewModel>).Cast<DialogFragmentInnerStack<TViewModel>>().ToList();
			var normalFragmentToPush = fragmentsToPush?.OfType<FragmentInnerStack<TViewModel>>().ToList() ?? new List<FragmentInnerStack<TViewModel>>();
			List<FragmentInnerStack<TViewModel>> fragmentListToPop = new();

			if (fragmentsToPop != null)
			{
				foreach (IFragmentInnerStack fragmentStack in fragmentsToPop)
				{
					if (fragmentStack is DialogFragmentInnerStack<TViewModel> dialogFragmentInnerStack)
					{
						Dismiss(fragmentManager, dialogFragmentInnerStack);
					}
					else if (fragmentStack is FragmentInnerStack<TViewModel> fragmentInnerStack)
					{
						fragmentListToPop.Add(fragmentInnerStack);
					}
				}
			}

			List<FragmentInnerStack<TViewModel>> kept;
			if (normalFragmentToPush.Count > 0 && fragmentActivity != null)
			{
				kept = normalFragmentToPush[0].FragmentHost.FragmentStack.OfType<FragmentInnerStack<TViewModel>>().Where(x => !normalFragmentToPush.Contains(x)).ToList();
			}
			else
			{
				normalFragmentToPush.Clear();

				ActivityInnerStack<TViewModel> activityTop;
				if (dialogFragmentToPush != null && dialogFragmentToPush.Count > 0)
				{
					activityTop = navigationStack.FindFirstOfType<ActivityInnerStack<TViewModel>>();
				}
				else
				{
					activityTop = navigationStack.Top as ActivityInnerStack<TViewModel>;
				}

				kept = activityTop?.FragmentStack.OfType<FragmentInnerStack<TViewModel>>().ToList() ?? new List<FragmentInnerStack<TViewModel>>();
			}

			Apply(fragmentManager, fragmentActivity, FragmentTransactionPlanner.Plan(kept, fragmentListToPop, normalFragmentToPush, x => IsManagedBy(fragmentManager, x), x => x.IsFragmentDestroyed));

			if (dialogFragmentToPush != null && dialogFragmentToPush.Count > 0)
			{
				foreach (DialogFragmentInnerStack<TViewModel> dialogFragment in dialogFragmentToPush)
				{
					Show(fragmentManager, dialogFragment);
				}
			}
		}

		private static void Apply(FragmentManager fragmentManager, IFragmentActivity fragmentActivity, List<FragmentOperation<FragmentInnerStack<TViewModel>>> operations)
		{
			if (operations.Count > 0)
			{
				FragmentTransaction transaction = fragmentManager.BeginTransaction();
				foreach (FragmentOperation<FragmentInnerStack<TViewModel>> operation in operations)
				{
					FragmentInnerStack<TViewModel> fragmentStack = operation.Fragment;
					switch (operation.Kind)
					{
						case FragmentOperationKind.Remove:
							transaction = transaction.Remove(Resolve(fragmentManager, fragmentStack));
							fragmentStack.FragmentHost.FragmentState.Removed(fragmentStack);
							break;
						case FragmentOperationKind.Detach:
							transaction = transaction.Detach(Resolve(fragmentManager, fragmentStack));
							break;
						case FragmentOperationKind.Attach:
							transaction = transaction.Attach(Resolve(fragmentManager, fragmentStack));
							break;
						case FragmentOperationKind.Replace:
							transaction = transaction.Replace(fragmentActivity.FragmentContainerId, fragmentStack.Fragment, fragmentStack.FragmentTag);
							break;
						case FragmentOperationKind.Recreate:
							fragmentStack.RecreateFragment();
							transaction = transaction.Replace(fragmentActivity.FragmentContainerId, fragmentStack.Fragment, fragmentStack.FragmentTag);
							break;
					}
				}

				transaction.CommitAllowingStateLoss();
			}
		}

		private static void RegisterLifecycleCallbacks(Android.App.Activity activity)
		{
			if (!_lifecycleCallbacksRegistered && activity?.Application is { } application)
			{
				application.RegisterActivityLifecycleCallbacks(new HostLifecycleCallbacks(OnLifecycle));
				_lifecycleCallbacksRegistered = true;
			}
		}

		private static void OnLifecycle(Android.App.Activity activity, HostCallback callback)
		{
			switch (HostCallbacks.Synchronization(callback, activity is BaseFragmentActivity<TViewModel>))
			{
				case HostSynchronization.AfterRecreation when activity is AppCompatActivity appCompatActivity:
					Synchronize(appCompatActivity, recreated: true);
					break;
				case HostSynchronization.IfDeferred when activity is AppCompatActivity appCompatActivity:
					SynchronizeIfDeferred(appCompatActivity);
					break;
				case HostSynchronization.ForgetRemovals:
					StateSaved(activity);
					break;
			}
		}

		internal static void Synchronize(AppCompatActivity activity, bool recreated)
		{
			ActivityInnerStack<TViewModel> host = HostOf(activity);
			if (host == null)
			{
				return;
			}

			List<IFragmentInnerStack> popped = host.FragmentState.TakePopped();
			List<DialogFragmentInnerStack<TViewModel>> deferredDialogs = host.FragmentState.TakeDeferredPushes().OfType<DialogFragmentInnerStack<TViewModel>>().ToList();

			FragmentManager fragmentManager = activity.SupportFragmentManager;
			foreach (DialogFragmentInnerStack<TViewModel> dialogFragmentInnerStack in popped.OfType<DialogFragmentInnerStack<TViewModel>>())
			{
				Dismiss(fragmentManager, dialogFragmentInnerStack);
			}

			if (activity is IFragmentActivity fragmentActivity)
			{
				List<FragmentInnerStack<TViewModel>> kept = host.FragmentStack.OfType<FragmentInnerStack<TViewModel>>().ToList();
				List<FragmentInnerStack<TViewModel>> fragmentListToPop = popped.OfType<FragmentInnerStack<TViewModel>>().ToList();
				Apply(fragmentManager, fragmentActivity, FragmentTransactionPlanner.PlanSynchronization(kept, fragmentListToPop, x => IsManagedBy(fragmentManager, x), x => x.IsFragmentDestroyed));
			}

			List<DialogFragmentInnerStack<TViewModel>> dialogs = host.NavigationStack._innerStacks.OfType<DialogFragmentInnerStack<TViewModel>>().Where(x => x.FragmentHost == host).ToList();
			foreach (FragmentOperation<DialogFragmentInnerStack<TViewModel>> operation in FragmentTransactionPlanner.PlanDialogs(dialogs, deferredDialogs, recreated, x => IsManagedBy(fragmentManager, x), x => x.IsFragmentDestroyed))
			{
				if (operation.Kind == FragmentOperationKind.Recreate)
				{
					operation.Fragment.RecreateFragment();
				}

				Show(fragmentManager, operation.Fragment);
			}
		}

		internal static void SynchronizeIfDeferred(AppCompatActivity activity)
		{
			if (HostOf(activity) is { FragmentState.HasDeferredOperations: true })
			{
				Synchronize(activity, recreated: false);
			}
		}

		internal static bool Hosts(Android.App.Activity activity, ActivityInnerStack<TViewModel> host)
		{
			return ActivityInnerStack<TViewModel>.Registry.Hosts(HostKeyOf(activity), host);
		}

		private static ActivityInnerStack<TViewModel> HostOf(Android.App.Activity activity)
		{
			return ActivityInnerStack<TViewModel>.Registry.Find(HostKeyOf(activity));
		}

		private static string HostKeyOf(Android.App.Activity activity) => activity.Intent?.GetStringExtra(NavigationConstants.HOST_PARAMETER_CODE);

		private static void Show(FragmentManager fragmentManager, DialogFragmentInnerStack<TViewModel> dialogFragmentInnerStack)
		{
			//DialogFragment.Show commits without allowing a state loss: it throws once the activity has saved its state
			fragmentManager.BeginTransaction().Add(dialogFragmentInnerStack.Fragment, dialogFragmentInnerStack.FragmentTag).CommitAllowingStateLoss();
		}

		private static void Dismiss(FragmentManager fragmentManager, DialogFragmentInnerStack<TViewModel> dialogFragmentInnerStack)
		{
			if (IsManagedBy(fragmentManager, dialogFragmentInnerStack))
			{
				((DialogFragment)Resolve(fragmentManager, dialogFragmentInnerStack)).DismissAllowingStateLoss();
				dialogFragmentInnerStack.FragmentHost.FragmentState.Removed(dialogFragmentInnerStack);
			}
		}

		internal static void StateSaved(Android.App.Activity activity)
		{
			HostOf(activity)?.FragmentState.StateSaved();
		}

		private static Fragment Resolve(FragmentManager fragmentManager, IFragmentInnerStack fragmentStack)
		{
			return fragmentManager.FindFragmentByTag(fragmentStack.FragmentTag) ?? fragmentStack.Fragment;
		}

		private static bool IsManagedBy(FragmentManager fragmentManager, IFragmentInnerStack fragmentStack)
		{
			if (fragmentManager.FindFragmentByTag(fragmentStack.FragmentTag) != null)
			{
				return true;
			}

			Fragment fragment = fragmentStack.Fragment;
			if (fragment.Handle == IntPtr.Zero)
			{
				return false;
			}

			//a fragment whose transaction is still pending is not found by tag yet: only the deprecated getter is already set once it is placed in a transaction
#pragma warning disable CS0618
			return fragmentManager.Equals(fragment.FragmentManager);
#pragma warning restore CS0618
		}

		public void ReplaceDisposedFragment(Fragment fragment)
		{
			foreach (InnerStack<TViewModel> innerStack in _innerStacks)
			{
				if (innerStack is FragmentInnerStack<TViewModel> fragmentStack1 && fragmentStack1.FragmentTag == fragment.Tag)
				{
					fragmentStack1.Fragment = fragment;
				}
				else if (innerStack is ActivityInnerStack<TViewModel> activityInnerStack && activityInnerStack.FragmentStack.Count > 0)
				{
					foreach (InnerStack<TViewModel> stack in activityInnerStack.FragmentStack)
					{
						if (stack is FragmentInnerStack<TViewModel> fragmentInnerStack2 && fragmentInnerStack2.FragmentTag == fragment.Tag)
						{
							fragmentInnerStack2.Fragment = fragment;
						}
					}
				}
			}
		}
	}
}