using CompanyScorecard.Application.Features.Auth.Commands.Login;
using CompanyScorecard.Application.Features.Customers.Commands.Create;
using CompanyScorecard.Application.Features.Customers.Constants;
using CompanyScorecard.Application.Features.Customers.Queries.GetList;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

[Trait("Category", "Unit")]
public class ValidatorTests
{
    [Theory]
    [InlineData("", "sifre-1234567")]
    [InlineData("selim@boreas.com.tr", "")]
    public void Login_RequiresEmailAndPassword(string email, string password) =>
        new LoginCommandValidator().Validate(new LoginCommand(email, password)).IsValid.ShouldBeFalse();

    [Fact]
    public void CreateCustomer_RequiresTitle() =>
        new CreateCustomerCommandValidator().Validate(new CreateCustomerCommand("", null)).IsValid.ShouldBeFalse();

    [Fact]
    public void CreateCustomer_RejectsTooLongTitle() =>
        new CreateCustomerCommandValidator().Validate(new CreateCustomerCommand(new string('a', 201), null)).IsValid.ShouldBeFalse();

    [Fact]
    public void CreateCustomer_AcceptsValidInput() =>
        new CreateCustomerCommandValidator().Validate(new CreateCustomerCommand("Ege Enerji A.Ş.", "Can Öztürk")).IsValid.ShouldBeTrue();

    [Theory]
    [InlineData(-1, 20)]
    [InlineData(0, 0)]
    [InlineData(0, 101)]
    [InlineData(100_001, 20)]
    [InlineData(int.MaxValue, 100)]
    public void GetListCustomer_RejectsOutOfRangePaging(int pageIndex, int pageSize) =>
        new GetListCustomerQueryValidator().Validate(new GetListCustomerQuery(pageIndex, pageSize)).IsValid.ShouldBeFalse();

    [Fact]
    public void GetListCustomer_AcceptsPageIndexAtUpperBound() =>
        new GetListCustomerQueryValidator().Validate(new GetListCustomerQuery(GetListCustomerQueryValidator.MaxPageIndex, 100)).IsValid.ShouldBeTrue();

    [Fact]
    public void GetListCustomer_PageIndexAboveUpperBound_HasTurkishMessage() =>
        new GetListCustomerQueryValidator().Validate(new GetListCustomerQuery(int.MaxValue, 100))
            .Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe(CustomersMessages.PageIndexTooLarge);
}
