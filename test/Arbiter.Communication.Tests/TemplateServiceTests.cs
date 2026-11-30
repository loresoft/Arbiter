using Arbiter.Communication.Email;
using Arbiter.Communication.Sms;
using Arbiter.Communication.Template;
using Arbiter.Communication.Tests.Templates;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

namespace Arbiter.Communication.Tests;

public class TemplateServiceTests : TestBase
{
    [Test]
    public Task GetResourceTemplateEmail()
    {
        var templateService = Services.GetRequiredService<ITemplateService>();
        templateService.Should().NotBeNull();

        var result = templateService.TryGetTemplate<EmailTemplate>(TemplateNames.ResetPasswordEmail, out var template);
        result.Should().BeTrue();

        template.Should().NotBeNull();
        template.Subject.Should().Be("Reset Password{% if ProductName != blank %} for {{ ProductName }}{% endif %}");
        template.HtmlBody.Should().NotBeEmpty();
        template.TextBody.Should().NotBeEmpty();

        return Task.CompletedTask;
    }

    [Test]
    public Task GetResourceTemplateSms()
    {
        var templateService = Services.GetRequiredService<ITemplateService>();
        templateService.Should().NotBeNull();

        var result = templateService.TryGetTemplate<SmsTemplate>(TemplateNames.VerificationCode, out var template);
        result.Should().BeTrue();

        template.Should().NotBeNull();
        template.Message.Should().Be("Your verification code{% if ProductName != blank %} for {{ ProductName }}{% endif %} is {{ Code }}.");

        return Task.CompletedTask;
    }

    [Test]
    public Task GetResourceTemplateNotFound()
    {
        var templateService = Services.GetRequiredService<ITemplateService>();
        templateService.Should().NotBeNull();

        var result = templateService.TryGetTemplate<EmailTemplate>("non-existent-template", out var template);
        result.Should().BeFalse();

        template.Subject.Should().BeNull();
        template.HtmlBody.Should().BeNull();
        template.TextBody.Should().BeNull();

        return Task.CompletedTask;
    }

    [Test]
    public Task ApplyTemplateModel()
    {
        var templateService = Services.GetRequiredService<ITemplateService>();

        var model = new TemplateModel
        {
            ProductName = "Arbiter",
            Code = "123456",
            User = new TemplateUser { DisplayName = "Test User" },
        };

        var result = templateService.ApplyTemplate(
            "Hi {{ User.DisplayName }}, your code{% if ProductName != blank %} for {{ ProductName }}{% endif %} is {{ Code }}.",
            model);

        result.Should().Be("Hi Test User, your code for Arbiter is 123456.");

        return Task.CompletedTask;
    }

    [Test]
    public Task ApplyTemplateModelIgnoreCase()
    {
        var templateService = Services.GetRequiredService<ITemplateService>();

        var model = new TemplateModel
        {
            ProductName = "Arbiter",
            Code = "123456",
            User = new TemplateUser { DisplayName = "Test User" },
        };

        var result = templateService.ApplyTemplate("{{ user.displayName }} {{ productName }} {{ code }}", model);

        result.Should().Be("Test User Arbiter 123456");

        return Task.CompletedTask;
    }

    private sealed class TemplateModel
    {
        public string? ProductName { get; set; }
        public string? Code { get; set; }
        public TemplateUser? User { get; set; }
    }

    private sealed class TemplateUser
    {
        public string? DisplayName { get; set; }
    }
}
