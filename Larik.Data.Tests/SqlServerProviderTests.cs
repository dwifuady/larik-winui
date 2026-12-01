using Larik.Data;
using Larik.Data.SqlServer;
using Xunit;

namespace Larik.Data.Tests;

/// <summary>The provider's declared knobs, checked where they are cheap to check.</summary>
public sealed class SqlServerProviderTests
{
    [Fact]
    public void Declares_a_query_timeout_in_the_advanced_section()
    {
        var setting = Assert.Single(new SqlServerProvider().Settings, item => item.Key == "queryTimeout");

        Assert.Equal(ProviderSettingKind.Number, setting.Kind);
        Assert.True(setting.IsAdvanced);
        Assert.Equal("60", setting.DefaultValue);
    }

    [Fact]
    public void Describes_its_endpoint_from_the_server()
    {
        var profile = new ConnectionProfile { ProviderId = "mssql" };
        profile.Values["server"] = @"(localdb)\MSSQLLocalDB";

        Assert.Equal(
            @"SQL Server · (localdb)\MSSQLLocalDB",
            new SqlServerProvider().DescribeEndpoint(profile));
    }

    [Fact]
    public void Trust_server_certificate_defaults_off_for_new_remote_connections()
    {
        var setting = Assert.Single(
            new SqlServerProvider().Settings,
            item => item.Key == "trustServerCertificate");

        Assert.Equal(ProviderSettingKind.Boolean, setting.Kind);
        Assert.Equal("false", setting.DefaultValue);
    }

    [Fact]
    public void Warns_only_when_a_remote_connection_trusts_any_certificate()
    {
        var provider = new SqlServerProvider();

        var remoteTrusted = new ConnectionProfile { ProviderId = "mssql" };
        remoteTrusted.Values["server"] = "db.internal";
        remoteTrusted.Values["trustServerCertificate"] = "true";
        Assert.NotNull(provider.DescribeSecurityWarning(remoteTrusted));

        var remoteVerified = new ConnectionProfile { ProviderId = "mssql" };
        remoteVerified.Values["server"] = "db.internal";
        Assert.Null(provider.DescribeSecurityWarning(remoteVerified));

        var localTrusted = new ConnectionProfile { ProviderId = "mssql" };
        localTrusted.Values["server"] = @"(localdb)\MSSQLLocalDB";
        localTrusted.Values["trustServerCertificate"] = "true";
        Assert.Null(provider.DescribeSecurityWarning(localTrusted));
    }

    [Theory]
    [InlineData(18487, ConnectionFailureKind.PasswordExpired)]
    [InlineData(18488, ConnectionFailureKind.PasswordMustChange)]
    [InlineData(18486, ConnectionFailureKind.AccountLocked)]
    [InlineData(15113, ConnectionFailureKind.AccountLocked)]
    [InlineData(18462, ConnectionFailureKind.PasswordPolicy)]
    [InlineData(18463, ConnectionFailureKind.PasswordPolicy)]
    [InlineData(18464, ConnectionFailureKind.PasswordPolicy)]
    [InlineData(18465, ConnectionFailureKind.PasswordPolicy)]
    [InlineData(18466, ConnectionFailureKind.PasswordPolicy)]
    [InlineData(18467, ConnectionFailureKind.PasswordPolicy)]
    [InlineData(18468, ConnectionFailureKind.PasswordPolicy)]
    [InlineData(15114, ConnectionFailureKind.PasswordPolicy)]
    [InlineData(15116, ConnectionFailureKind.PasswordPolicy)]
    [InlineData(15118, ConnectionFailureKind.PasswordPolicy)]
    [InlineData(15120, ConnectionFailureKind.PasswordPolicy)]
    [InlineData(18456, ConnectionFailureKind.AuthenticationFailed)]
    [InlineData(18470, ConnectionFailureKind.AuthenticationFailed)]
    [InlineData(18471, ConnectionFailureKind.AuthenticationFailed)]
    [InlineData(-2, ConnectionFailureKind.Unreachable)]
    [InlineData(53, ConnectionFailureKind.Unreachable)]
    [InlineData(10061, ConnectionFailureKind.Unreachable)]
    [InlineData(50000, ConnectionFailureKind.Unknown)]
    public void Classifies_sql_server_error_numbers(int errorNumber, ConnectionFailureKind expected) =>
        Assert.Equal(expected, SqlServerProvider.ClassifySqlErrorNumber(errorNumber));

    [Fact]
    public void Non_sql_exceptions_classify_as_unknown() =>
        Assert.Equal(
            ConnectionFailureKind.Unknown,
            new SqlServerProvider().ClassifyConnectionFailure(new InvalidOperationException("boom")));

    [Fact]
    public void Password_change_is_offered_only_for_sql_authentication_profiles()
    {
        var provider = new SqlServerProvider();

        var integrated = new ConnectionProfile { ProviderId = "mssql" };
        integrated.Values["server"] = @"(localdb)\MSSQLLocalDB";
        Assert.False(provider.CanChangePassword(integrated));

        var missingServer = new ConnectionProfile { ProviderId = "mssql" };
        missingServer.Values["user"] = "app_user";
        Assert.False(provider.CanChangePassword(missingServer));

        var sqlAuth = new ConnectionProfile { ProviderId = "mssql" };
        sqlAuth.Values["server"] = @"(localdb)\MSSQLLocalDB";
        sqlAuth.Values["user"] = "app_user";
        Assert.True(provider.CanChangePassword(sqlAuth));
    }

    [Fact]
    public async Task Change_password_rejects_integrated_empty_and_overlong_passwords()
    {
        var provider = new SqlServerProvider();

        var integrated = new ConnectionProfile { ProviderId = "mssql" };
        integrated.Values["server"] = @"(localdb)\MSSQLLocalDB";
        await Assert.ThrowsAsync<NotSupportedException>(() =>
            provider.ChangePasswordAsync(integrated, "ValidPass!123"));

        var sqlAuth = new ConnectionProfile { ProviderId = "mssql" };
        sqlAuth.Values["server"] = @"(localdb)\MSSQLLocalDB";
        sqlAuth.Values["user"] = "app_user";
        await Assert.ThrowsAsync<ArgumentException>(() =>
            provider.ChangePasswordAsync(sqlAuth, string.Empty));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            provider.ChangePasswordAsync(sqlAuth, new string('A', 129)));
    }

    [Fact]
    public async Task Default_provider_contract_members_report_no_password_change_support()
    {
        IDatabaseProvider provider = new Larik.Data.Demo.DemoProvider();
        var profile = new ConnectionProfile { ProviderId = provider.Id };

        Assert.Equal(ConnectionFailureKind.Unknown, provider.ClassifyConnectionFailure(new Exception("fail")));
        Assert.False(provider.CanChangePassword(profile));
        await Assert.ThrowsAsync<NotSupportedException>(() =>
            provider.ChangePasswordAsync(profile, "NewPass!123"));
    }
}
