using System.Globalization;
using System.Resources;

public static class EvalLabels
{
    public static ResourceManager ResourceManager { get; } = new("SkillEvaluation.Labels", typeof(EvalLabels).Assembly);
    private static string Get(string name) => ResourceManager.GetString(name, CultureInfo.CurrentUICulture)!;
    public static string Reading_Channel => Get(nameof(Reading_Channel));
    public static string Reading_Number => Get(nameof(Reading_Number));
    public static string Reading_Label => Get(nameof(Reading_Label));
    public static string Reading_Area => Get(nameof(Reading_Area));
    public static string Reading_Mode => Get(nameof(Reading_Mode));
    public static string CustomLabel => Get(nameof(CustomLabel));
    public static string Mode_A => Get(nameof(Mode_A));
    public static string Mode_B => Get(nameof(Mode_B));
}
