using Api.Controllers;
using Common;
using Microsoft.AspNetCore.Mvc.ApplicationModels;

namespace Api;

/// <summary>Both literal paths dispatch directly to the same MVC action and validation pipeline.</summary>
internal sealed class IngestionRoute(string path) : IControllerModelConvention
{
	internal static bool IsValid(string? value)
	{
		if (string.IsNullOrEmpty(value) || !value.StartsWith('/') || value.Contains("//")) return false;
		var segments = value.TrimEnd('/').Split('/').Skip(1).ToArray();
		if (segments.Length == 0 || segments[0].Equals("swagger", StringComparison.OrdinalIgnoreCase)
			|| value.TrimEnd('/').Equals("/metrics", StringComparison.OrdinalIgnoreCase)) return false;

		return segments.All(segment => segment is not ("." or "..") &&
			segment.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' or '~'));
	}

	public void Apply(ControllerModel controller)
	{
		if (controller.ControllerType != typeof(AmbientWeatherMetricsController) ||
			path.TrimEnd('/').Equals(ApiSettings.LegacyIngestionPath, StringComparison.OrdinalIgnoreCase))
			return;

		var selector = new SelectorModel(controller.Selectors.Single());
		selector.AttributeRouteModel!.Template = path;
		controller.Selectors.Add(selector);
	}
}
