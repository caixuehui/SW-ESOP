namespace Esop.Api.Models.Dtos.Admin;

public class ProcessTypeAdminBrief
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsEnabled { get; set; }
}

public class ProcessTypeCreateDto
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsEnabled { get; set; } = true;
}

public class ProcessTypeUpdateDto
{
    public string? Name { get; set; }
    public bool? IsEnabled { get; set; }
}

public class CodesRequest
{
    public List<string> Codes { get; set; } = new();
}
