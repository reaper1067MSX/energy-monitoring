namespace VoltTray.Core.Safety;

public sealed class CriticalBatteryPercentRule : IShutdownTriggerRule
{
    public ShutdownTriggerEvaluation Evaluate(ShutdownEvaluationContext context)
    {
        if (context.CriticalBatteryPercentThreshold is not int threshold ||
            threshold <= 0 ||
            context.BatteryPercentage is not int batteryPercentage)
        {
            return default;
        }

        if (batteryPercentage > threshold)
        {
            return default;
        }

        return new ShutdownTriggerEvaluation(
            Applies: true,
            IsTriggered: true,
            RequiresDebounce: true,
            TriggerReason: $"Battery percentage critical ({batteryPercentage}% <= {threshold}%)");
    }
}
