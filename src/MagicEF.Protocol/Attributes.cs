namespace MagicEF.Protocol;

[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class MagicEfIgnoreAttribute : Attribute;

[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class MagicEfReadOnlyAttribute : Attribute;

