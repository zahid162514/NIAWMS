namespace NIAWMS.Application.Organization;

/// <summary>Resolves an eligible employee for an account; callers still enforce actor and record scope.</summary>
public interface IPeopleDirectory
{
    Task<RequestPerson?> PersonAsync(Guid userId);
}
