using System.Reflection;
using Ben.Data.WebApi.Controllers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace Ben.Web.Tests.Controllers;

/// <summary>
/// Ben, 12/03/2026: a 371 MB session from the Vanderbilt recording would never finish sending from
/// the phone. <see cref="DisableRequestSizeLimitAttribute"/> lifts the request-size ceiling but not
/// the form reader's own, which ASP.NET keeps at 128 MB for any upload read as a form. So every
/// session bundle over 128 MB was refused, whatever the request limit said.
/// </summary>
public class LargeUploadLimitTests
{
    /// <summary>Every action that takes a form upload and lifts the request ceiling.</summary>
    private static IEnumerable<MethodInfo> UnlimitedFormUploads() =>
        from type in typeof(FieldSessionUploadController).Assembly.GetTypes()
        where typeof(ControllerBase).IsAssignableFrom(type) && !type.IsAbstract
        from method in type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
        where method.GetCustomAttribute<DisableRequestSizeLimitAttribute>() is not null
        where method.GetParameters().Any(p => p.ParameterType == typeof(IFormFile)
                                           || p.ParameterType == typeof(IFormFileCollection)
                                           || p.ParameterType == typeof(IFormCollection))
              || method.GetCustomAttribute<ConsumesAttribute>()?.ContentTypes.Contains("multipart/form-data") == true
        select method;

    [Fact]
    public void The_session_bundle_door_is_one_of_them()
    {
        Assert.Contains(UnlimitedFormUploads(), m => m.Name == nameof(FieldSessionUploadController.SubmitBundle));
    }

    [Fact]
    public void An_upload_with_no_request_ceiling_has_no_128_MB_form_ceiling_either()
    {
        var capped = UnlimitedFormUploads()
            // An action that names its own form limit chose it (the canvas's 25 MB); only the
            // framework's unspoken 128 MB is the bug.
            .Where(m => m.GetCustomAttribute<RequestFormLimitsAttribute>() is null)
            .Select(m => $"{m.DeclaringType!.Name}.{m.Name}")
            .ToList();
        Assert.True(capped.Count == 0, "Still refused past 128 MB: " + string.Join(", ", capped));
    }
}
