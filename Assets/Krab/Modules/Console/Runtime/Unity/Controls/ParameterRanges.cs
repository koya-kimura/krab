using System.Globalization;
using Krab.Console.Core.Parameters;

namespace Krab.Console.Unity.Controls
{
    /// <summary>
    /// A slider's own range, set from its right-click window (<see cref="RangePopup"/>): kept per parameter id with the
    /// settings (<see cref="ConsoleStore"/>, so it goes into a build) and put back when the slider is made.
    /// </summary>
    public static class ParameterRanges
    {
        private const string PrefsPrefix = "Krab.Console.Range.";

        /// <summary>The saved range on the parameter, if there is one it can have.</summary>
        public static void Apply(ConsoleParameter parameter)
        {
            if (parameter == null || !TryLoad(parameter.Id, out var min, out var max)) return;

            if (parameter.CanHaveRange(min, max)) parameter.SetRange(min, max, ParameterSource.Ui);
        }

        public static void Set(ConsoleParameter parameter, double min, double max)
        {
            if (parameter == null || !parameter.CanHaveRange(min, max)) return;

            parameter.SetRange(min, max, ParameterSource.Ui);
            if (min.Equals(parameter.BaseMin) && max.Equals(parameter.BaseMax))
            {
                ConsoleStore.Delete(PrefsPrefix + parameter.Id);
                return;
            }

            ConsoleStore.SetString(PrefsPrefix + parameter.Id,
                min.ToString("R", CultureInfo.InvariantCulture) + ";" + max.ToString("R", CultureInfo.InvariantCulture));
        }

        /// <summary>Back to the range it was made with.</summary>
        public static void Reset(ConsoleParameter parameter) => Set(parameter, parameter.BaseMin, parameter.BaseMax);

        public static bool IsChanged(ConsoleParameter parameter) =>
            !parameter.Min.Equals(parameter.BaseMin) || !parameter.Max.Equals(parameter.BaseMax);

        private static bool TryLoad(string id, out double min, out double max)
        {
            min = max = 0;
            var text = ConsoleStore.GetString(PrefsPrefix + id, string.Empty);
            var parts = text.Split(';');
            return parts.Length == 2 &&
                   double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out min) &&
                   double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out max);
        }
    }
}
