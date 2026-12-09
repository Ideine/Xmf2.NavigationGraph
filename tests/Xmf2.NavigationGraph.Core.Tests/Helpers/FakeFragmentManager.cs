using System.Collections.Generic;
using System.Linq;
using Xmf2.NavigationGraph.Droid;

namespace Xmf2.NavigationGraph.Core.Tests.Helpers;

//follows androidx.fragment 1.8: a detached fragment stays managed with its state, a replaced or removed one outside the back stack is destroyed (and disposed by the Idelink fragments, not by the BaseFragment of the library)
public sealed class FakeFragmentManager
{
	private readonly bool _disposesDestroyedFragments;
	private readonly Dictionary<string, bool> _attachedByFragment = new();
	private readonly List<string> _attachOrder = new();
	private readonly HashSet<string> _destroyed = new();
	private Dictionary<string, bool> _savedAttachedByFragment = new();
	private List<string> _savedAttachOrder = new();
	private readonly List<List<FragmentOperation<string>>> _pendingTransactions = new();
	private readonly HashSet<string> _placedByPendingTransaction = new();
	private readonly List<DialogInstance> _dialogs = new();
	private List<DialogInstance> _savedDialogs = new();

	public FakeFragmentManager(bool disposesDestroyedFragments = true)
	{
		_disposesDestroyedFragments = disposesDestroyedFragments;
	}

	public List<string> Problems { get; } = new();

	public IReadOnlyCollection<string> Managed => _attachedByFragment.Keys;

	public IReadOnlyList<string> Attached => _attachOrder.Where(x => _attachedByFragment.TryGetValue(x, out bool attached) && attached).ToList();

	public IReadOnlyList<DialogInstance> Dialogs => _dialogs;

	public int SavedFragmentCount => _attachedByFragment.Count;

	//androidx gives a fragment its manager as soon as it is placed in a transaction, before the transaction runs
	public bool IsManaged(string fragment) => _attachedByFragment.ContainsKey(fragment) || _placedByPendingTransaction.Contains(fragment) || FindDialog(fragment) != null;

	//a disposed peer, or the BaseFragment of the library that tracks its OnDestroy
	public bool IsDestroyed(string fragment) => _destroyed.Contains(fragment);

	public DialogInstance FindDialog(string tag) => _dialogs.FirstOrDefault(x => x.Tag == tag);

	//androidx executes the pending transactions before saving its state
	public void SaveState()
	{
		ExecutePendingTransactions();
		_savedAttachedByFragment = new Dictionary<string, bool>(_attachedByFragment);
		_savedAttachOrder = new List<string>(_attachOrder);
		_savedDialogs = new List<DialogInstance>(_dialogs);
	}

	//every fragment of the destroyed activity is destroyed; only the saved ones come back, as new instances found by their tag
	public void RecreateFromSavedState()
	{
		_destroyed.UnionWith(_attachedByFragment.Keys);
		_attachedByFragment.Clear();
		_attachOrder.Clear();
		_pendingTransactions.Clear();
		_placedByPendingTransaction.Clear();

		foreach ((string fragment, bool attached) in _savedAttachedByFragment)
		{
			_attachedByFragment[fragment] = attached;
			_destroyed.Remove(fragment);
		}

		_attachOrder.AddRange(_savedAttachOrder);

		foreach (DialogInstance dialog in _dialogs)
		{
			dialog.Destroy(_disposesDestroyedFragments);
		}

		_dialogs.Clear();
		_dialogs.AddRange(_savedDialogs.Select(x => x.Restore()));
	}

	public void Show(DialogInstance dialog)
	{
		if (dialog.Destroyed)
		{
			Problems.Add($"Add {dialog}: shows a destroyed dialog");
			return;
		}

		_dialogs.Add(dialog);
	}

	//DismissAllowingStateLoss: the dialog removes itself from the manager that holds it
	public void Dismiss(DialogInstance dialog)
	{
		if (dialog.Disposed)
		{
			Problems.Add($"Dismiss {dialog}: dismisses a disposed dialog (ObjectDisposedException)");
			return;
		}

		if (!_dialogs.Remove(dialog))
		{
			Problems.Add($"Dismiss {dialog}: the manager does not hold this instance, the dialog it holds stays displayed");
			return;
		}

		dialog.Destroy(_disposesDestroyedFragments);
	}

	internal void Commit(List<FragmentOperation<string>> operations)
	{
		_pendingTransactions.Add(operations);
		_placedByPendingTransaction.UnionWith(operations.Where(x => x.Kind is FragmentOperationKind.Replace or FragmentOperationKind.Recreate).Select(x => x.Fragment));
	}

	public void ExecutePendingTransactions()
	{
		_placedByPendingTransaction.Clear();
		foreach (List<FragmentOperation<string>> transaction in _pendingTransactions)
		{
			Apply(transaction);
		}

		_pendingTransactions.Clear();
	}

	internal void Apply(IEnumerable<FragmentOperation<string>> operations)
	{
		foreach (FragmentOperation<string> operation in operations)
		{
			string fragment = operation.Fragment;
			switch (operation.Kind)
			{
				case FragmentOperationKind.Remove:
					if (_destroyed.Contains(fragment))
					{
						Problems.Add($"{operation}: removes a destroyed fragment");
						break;
					}

					if (_attachedByFragment.Remove(fragment))
					{
						_destroyed.Add(fragment);
					}

					break;
				case FragmentOperationKind.Detach:
					if (Usable(operation, "would flag it detached for good: it could never be added again"))
					{
						_attachedByFragment[fragment] = false;
					}

					break;
				case FragmentOperationKind.Attach:
					if (Usable(operation, "is a no-op: blank screen"))
					{
						_attachedByFragment[fragment] = true;
						_attachOrder.Remove(fragment);
						_attachOrder.Add(fragment);
					}

					break;
				case FragmentOperationKind.Recreate:
					if (!_destroyed.Remove(fragment))
					{
						Problems.Add($"{operation}: the fragment is still alive, a second instance would get its tag");
						break;
					}

					goto case FragmentOperationKind.Replace;
				case FragmentOperationKind.Replace:
					if (_destroyed.Contains(fragment))
					{
						Problems.Add($"{operation}: re-adds a destroyed fragment");
						break;
					}

					if (_attachedByFragment.TryGetValue(fragment, out bool attached) && !attached)
					{
						Problems.Add($"{operation}: a detached fragment is not added back by Replace, blank screen");
						break;
					}

					foreach (string other in Attached.Where(x => x != fragment).ToList())
					{
						_attachedByFragment.Remove(other);
						_destroyed.Add(other);
					}

					_attachedByFragment[fragment] = true;
					_attachOrder.Remove(fragment);
					_attachOrder.Add(fragment);
					break;
			}
		}
	}

	private bool Usable(FragmentOperation<string> operation, string unmanagedConsequence)
	{
		if (_destroyed.Contains(operation.Fragment))
		{
			Problems.Add($"{operation}: uses a destroyed fragment");
			return false;
		}

		if (!IsManaged(operation.Fragment))
		{
			Problems.Add($"{operation}: the fragment is not in the fragment manager, the operation {unmanagedConsequence}");
			return false;
		}

		return true;
	}
}
