using System;
using System.Collections.Generic;

namespace Xmf2.NavigationGraph.Droid
{
	internal enum FragmentOperationKind
	{
		Remove,
		Detach,
		Attach,
		Replace,
		Recreate
	}

	internal readonly struct FragmentOperation<TFragment>
	{
		public FragmentOperationKind Kind { get; }

		public TFragment Fragment { get; }

		public FragmentOperation(FragmentOperationKind kind, TFragment fragment)
		{
			Kind = kind;
			Fragment = fragment;
		}

		public override string ToString() => $"{Kind} {Fragment}";
	}

	internal static class FragmentTransactionPlanner
	{
		internal static List<FragmentOperation<TFragment>> Plan<TFragment>(IReadOnlyList<TFragment> kept, IReadOnlyList<TFragment> popped, IReadOnlyList<TFragment> pushed, Func<TFragment, bool> isManaged, Func<TFragment, bool> isDisposed) where TFragment : class
		{
			List<FragmentOperation<TFragment>> operations = Removals(popped, isManaged);

			if (pushed.Count > 0)
			{
				TFragment covered = LastManaged(kept, kept.Count, isManaged);
				foreach (TFragment fragment in pushed)
				{
					if (covered != null)
					{
						operations.Add(new FragmentOperation<TFragment>(FragmentOperationKind.Detach, covered));
					}

					operations.Add(new FragmentOperation<TFragment>(FragmentOperationKind.Replace, fragment));
					covered = fragment;
				}
			}
			else if (popped.Count > 0 && kept.Count > 0)
			{
				TFragment top = kept[^1];
				operations.Add(new FragmentOperation<TFragment>(Reveal(top, isManaged, isDisposed), top));
			}

			return operations;
		}

		internal static List<FragmentOperation<TFragment>> PlanSynchronization<TFragment>(IReadOnlyList<TFragment> kept, IReadOnlyList<TFragment> popped, Func<TFragment, bool> isManaged, Func<TFragment, bool> isDisposed) where TFragment : class
		{
			List<FragmentOperation<TFragment>> operations = Removals(popped, isManaged);
			if (kept.Count == 0)
			{
				return operations;
			}

			TFragment top = kept[^1];
			if (isManaged(top))
			{
				if (operations.Count > 0)
				{
					operations.Add(new FragmentOperation<TFragment>(FragmentOperationKind.Attach, top));
				}

				return operations;
			}

			TFragment covered = LastManaged(kept, kept.Count - 1, isManaged);
			if (covered != null)
			{
				operations.Add(new FragmentOperation<TFragment>(FragmentOperationKind.Detach, covered));
			}

			operations.Add(new FragmentOperation<TFragment>(Reveal(top, isManaged, isDisposed), top));
			return operations;
		}

		private static List<FragmentOperation<TFragment>> Removals<TFragment>(IReadOnlyList<TFragment> popped, Func<TFragment, bool> isManaged)
		{
			List<FragmentOperation<TFragment>> operations = new();
			foreach (TFragment fragment in popped)
			{
				if (isManaged(fragment))
				{
					operations.Add(new FragmentOperation<TFragment>(FragmentOperationKind.Remove, fragment));
				}
			}

			return operations;
		}

		private static FragmentOperationKind Reveal<TFragment>(TFragment top, Func<TFragment, bool> isManaged, Func<TFragment, bool> isDisposed)
		{
			if (isManaged(top))
			{
				return FragmentOperationKind.Attach;
			}

			return isDisposed(top) ? FragmentOperationKind.Recreate : FragmentOperationKind.Replace;
		}

		private static TFragment LastManaged<TFragment>(IReadOnlyList<TFragment> kept, int count, Func<TFragment, bool> isManaged) where TFragment : class
		{
			for (int index = count - 1 ; index >= 0 ; index--)
			{
				if (isManaged(kept[index]))
				{
					return kept[index];
				}
			}

			return null;
		}
	}
}
