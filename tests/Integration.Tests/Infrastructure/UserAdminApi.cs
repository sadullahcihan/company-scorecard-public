using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CompanyScorecard.Integration.Tests.Infrastructure;

/// <summary>Helpers of the user administration tests (spec 0012): the four write calls, the list, and direct reads of users and their events.</summary>
public static class UserAdminApi
{
    public const string NewUserPassword = "ilk-sifre-12345";

    public static Task<HttpResponseMessage> AddUserAsync(this HttpClient client, string? fullName, string? email, string? role, string? password = NewUserPassword) =>
        client.PostAsJsonAsync("/api/organization/users", new { fullName, email, role, password }, ApiClientExtensions.Ct);

    public static Task<HttpResponseMessage> ChangeRoleAsync(this HttpClient client, Guid id, string role, int version) =>
        client.PutAsJsonAsync($"/api/organization/users/{id}/role", new { role, version }, ApiClientExtensions.Ct);

    public static Task<HttpResponseMessage> DeactivateAsync(this HttpClient client, Guid id, int version) =>
        client.PostAsJsonAsync($"/api/organization/users/{id}/deactivate", new { version }, ApiClientExtensions.Ct);

    public static Task<HttpResponseMessage> ReactivateAsync(this HttpClient client, Guid id, int version) =>
        client.PostAsJsonAsync($"/api/organization/users/{id}/reactivate", new { version }, ApiClientExtensions.Ct);

    public static async Task<JsonElement> ListUsersAsync(this HttpClient client)
    {
        var response = await client.GetAsync("/api/organization/users", ApiClientExtensions.Ct);
        response.StatusCode.ShouldBeOk();
        return await response.ReadJsonAsync();
    }

    /// <summary>The version a client would send for this user, as the list shows it.</summary>
    public static int VersionOf(this JsonElement list, Guid id) =>
        list.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("id").GetGuid() == id).GetProperty("version").GetInt32();

    public static async Task<int> UserVersionAsync(this HttpClient owner, Guid id) => (await owner.ListUsersAsync()).VersionOf(id);

    public static async Task<Guid> IdOfEmailAsync(this ScorecardApiFactory factory, string email) => await factory.UserIdAsync(email);

    public static Task<User> UserRowAsync(this ScorecardApiFactory factory, Guid id) =>
        factory.QueryDatabaseAsync(context => context.Users.IgnoreQueryFilters().AsNoTracking().SingleAsync(u => u.Id == id, ApiClientExtensions.Ct));

    public static Task<int> UserCountAsync(this ScorecardApiFactory factory, TestOrganization organization) =>
        factory.QueryDatabaseAsync(context => context.Users.IgnoreQueryFilters().CountAsync(u => u.OrganizationId == organization.Id, ApiClientExtensions.Ct));

    /// <summary>The events about one user row, oldest first.</summary>
    public static Task<List<EventLog>> UserEventsAsync(this ScorecardApiFactory factory, Guid userId) =>
        factory.QueryDatabaseAsync(context =>
            context.EventLogs.IgnoreQueryFilters().AsNoTracking()
                .Where(e => e.EntityType == "User" && e.EntityId == userId)
                .OrderBy(e => e.CreatedAt).ThenBy(e => e.Id).ToListAsync(ApiClientExtensions.Ct));

    /// <summary>Every user event of the organization (entity type "User"), whatever the user.</summary>
    public static Task<List<EventLog>> UserEventsOfAsync(this ScorecardApiFactory factory, TestOrganization organization) =>
        factory.QueryDatabaseAsync(context =>
            context.EventLogs.IgnoreQueryFilters().AsNoTracking()
                .Where(e => e.OrganizationId == organization.Id && e.EntityType == "User")
                .OrderBy(e => e.CreatedAt).ThenBy(e => e.Id).ToListAsync(ApiClientExtensions.Ct));

    public static async Task<Guid> ChangedUserIdAsync(this HttpResponseMessage response) =>
        (await response.ReadJsonAsync()).GetProperty("changedUserId").GetGuid();

    private static void ShouldBeOk(this HttpStatusCode status) => Shouldly.ShouldBeTestExtensions.ShouldBe(status, HttpStatusCode.OK);
}
