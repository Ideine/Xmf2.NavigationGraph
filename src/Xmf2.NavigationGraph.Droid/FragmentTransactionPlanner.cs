using System;
using System.Collections.Generic;

namespace Xmf2.NavigationGraph.Droid
{
	internal enum FragmentOperationKind
	{
		Remove,
		Detach,
		Attach,
		Replace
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
		internal static List<FragmentOperation<TFragment>> Plan<TFragment>(IReadOnlyList<TFragment> kept, IReadOnlyList<TFragment> popped, IReadOnlyList<TFragment> pushed, Func<TFragment, bool> isManaged) where TFragment : class
		{
			List<FragmentOperation<TFragment>> operations = new();

			foreach (TFragment fragment in popped)
			{
				operations.Add(new FragmentOperation<TFragment>(FragmentOperationKind.Remove, fragment));
			}

			if (pushed.Count > 0)
			{
				TFragment covered = LastManaged(kept, isManaged);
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
				operations.Add(new FragmentOperation<TFragment>(isManaged(top) ? FragmentOperationKind.Attach : FragmentOperationKind.Replace, top));
			}

			return operations;
		}

		private static TFragment LastManaged<TFragment>(IReadOnlyList<TFragment> kept, Func<TFragment, bool> isManaged) where TFragment : class
		{
			for (int index = kept.Count - 1 ; index >= 0 ; index--)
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
