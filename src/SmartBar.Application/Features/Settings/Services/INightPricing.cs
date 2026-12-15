namespace SmartBar.Application.Features.Settings.Services;

public interface INightPricing
{
    /// <summary>True if the current shop-local time is inside the configured night window.</summary>
    Task<bool> IsNightAsync(CancellationToken cancellationToken);
}
