namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Session;

public static class SessionEndpointExtensions
{
    public static TBuilder RequireSession<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder =>
        builder.AddEndpointFilter<TBuilder, SessionEndpointFilter>();
}
