using System;
using System.Collections.Generic;
using Xmf2.NavigationGraph.Core.Interfaces;
using Xmf2.NavigationGraph.Droid.Interfaces;

namespace Xmf2.NavigationGraph.Droid
{
	public static class NavigationParameterContainer<TViewModel> where TViewModel : IViewModel
	{
		private static readonly Dictionary<string, object> _parameters = new();

		internal static string CreateNavigationParameter(object parameter)
		{
			string key = $"{parameter.GetType().Name}+{Guid.NewGuid():N}";
			_parameters.Add(key, parameter);
			return key;
		}

		public static TViewModel GetViewModel(string key) => Get<TViewModel>(key);
		public static IDeferredNavigationAction GetDeferredNavigationAction(string key) => Get<IDeferredNavigationAction>(key);

		internal static IDeferredNavigationAction FindDeferredNavigationAction(string key) => _parameters.TryGetValue(key, out object result) ? result as IDeferredNavigationAction : null;

		private static T Get<T>(string key)
		{
			if (_parameters.TryGetValue(key, out object result))
			{
				return (T)result;
			}

			throw new ArgumentOutOfRangeException($"The key {key} does not match any navigation parameters");
		}
	}
}