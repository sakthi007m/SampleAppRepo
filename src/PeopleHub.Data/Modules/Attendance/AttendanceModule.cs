using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace PeopleHub.Data.Modules.Attendance;

public static class AttendanceModule
{
    /// <summary>Registers the scoped attendance service and binds <see cref="AttendanceOptions"/> to the "Attendance" config section when an IConfiguration is available.</summary>
    public static IServiceCollection AddAttendanceModule(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddOptions<AttendanceOptions>()
            .Configure<IServiceProvider>((options, provider) =>
            {
                var configuration = provider.GetService<IConfiguration>();
                var section = configuration?.GetSection(AttendanceOptions.SectionName);
                if (section is null) return;

                string? standardHours = section[nameof(AttendanceOptions.StandardHours)];
                if (standardHours is not null)
                {
                    if (!decimal.TryParse(standardHours, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out decimal parsed))
                    {
                        throw new OptionsValidationException(nameof(AttendanceOptions), typeof(AttendanceOptions),
                            new[] { $"Attendance:StandardHours '{standardHours}' is not a number." });
                    }
                    options.StandardHours = parsed;
                }

                IConfigurationSection weekend = section.GetSection(nameof(AttendanceOptions.WeekendDays));
                if (weekend.Exists())
                {
                    var days = new List<DayOfWeek>();
                    foreach (IConfigurationSection child in weekend.GetChildren())
                    {
                        if (!Enum.TryParse(child.Value, ignoreCase: true, out DayOfWeek day))
                        {
                            throw new OptionsValidationException(nameof(AttendanceOptions), typeof(AttendanceOptions),
                                new[] { $"Attendance:WeekendDays value '{child.Value}' is not a day of week." });
                        }
                        days.Add(day);
                    }
                    options.WeekendDays = days;
                }
            })
            .Validate(o => o.StandardHours > 0 && o.StandardHours <= 24, "Attendance:StandardHours must be between 0 and 24.");
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<IAttendanceService, AttendanceService>();
        services.AddScoped<IHolidayService, HolidayService>();
        services.AddScoped<IShiftService, ShiftService>();
        return services;
    }
}
