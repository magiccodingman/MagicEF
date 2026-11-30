namespace MagicEF.Sample.Entities;

public partial class Widget
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

public partial class Enrollment
{
    public long ClientId { get; set; }
    public int ProgramId { get; set; }
}

