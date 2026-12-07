using Customers.Api.Features.RegisterCustomer;

namespace Customers.UnitTests.Features.RegisterCustomer;

public class RegisterCustomerPasswordPolicyTests
{
    private const string TooShort = "Senha deve ter no mínimo 15 caracteres.";
    private const string TooLong = "Senha deve ter no máximo 128 caracteres.";
    private const string TooWeak = "Senha muito fraca.";
    private const string TooCommon = "Senha muito comum.";
    private const string SameAsIdentity = "Senha não pode ser igual ao e-mail.";

    private static RegisterCustomerRequest RequestWith(string? password, string? email = null, string? cpf = null) => new(
        "Maria Silva", cpf ?? "52998224725", email ?? "ana@example.com", new DateOnly(1990, 1, 1), 1000m, password);

    // Cycles 8 distinct single-code-point emoji, so the weak check (every rune equals the first rune) never fires.
    private static string Emoji(int count) =>
        string.Concat(Enumerable.Range(0, count).Select(i => new[] { "🔐", "🔑", "🔒", "🎲", "🎯", "🧩", "🚀", "🌟" }[i % 8]));

    private static string Mixed(int codePoints)
    {
        var text = string.Concat(Enumerable.Repeat("ab", (codePoints + 1) / 2))[..codePoints];
        Assert.Equal(codePoints, text.Length);
        return text;
    }

    [Theory]
    [InlineData("girassol manso azul")]
    [InlineData("correct horse battery staple")]
    [InlineData("        xxxxxxx")]
    [InlineData("senha com espaços e acentuação")]
    public void Validate_PasswordWithoutCompositionRules_ReturnsNoErrors(string password)
    {
        // Arrange
        var request = RequestWith(password);

        // Act
        var errors = RegisterCustomerValidator.Validate(request);

        // Assert
        Assert.Empty(errors);
    }

    [Theory]
    [InlineData(14, false)]
    [InlineData(15, true)]
    [InlineData(128, true)]
    [InlineData(129, false)]
    public void Validate_AsciiPasswordLengthBoundaries_AcceptsOnlyFifteenToOneTwentyEight(int length, bool valid)
    {
        // Arrange
        var request = RequestWith(Mixed(length));

        // Act
        var errors = RegisterCustomerValidator.Validate(request);

        // Assert
        Assert.Equal(!valid, errors.ContainsKey("password"));
    }

    [Theory]
    [InlineData(14, false)]
    [InlineData(15, true)]
    [InlineData(128, true)]
    [InlineData(129, false)]
    public void Validate_EmojiPasswordLengthBoundaries_CountsCodePointsNotUtf16Chars(int codePoints, bool valid)
    {
        // Arrange: 15 emoji are 30 UTF-16 chars, 128 emoji are 256
        var request = RequestWith(Emoji(codePoints));

        // Act
        var errors = RegisterCustomerValidator.Validate(request);

        // Assert
        Assert.Equal(!valid, errors.ContainsKey("password"));
    }

    [Theory]
    [InlineData("1234567")]
    [InlineData("Zq9!")]
    [InlineData("abcdefghijklm")]
    public void Validate_TooShortPassword_ReturnsMinimumLengthMessage(string password)
    {
        // Arrange
        var request = RequestWith(password);

        // Act
        var errors = RegisterCustomerValidator.Validate(request);

        // Assert
        Assert.Equal(["password"], errors.Keys);
        Assert.Equal([TooShort], errors["password"]);
    }

    [Fact]
    public void Validate_TooShortEmojiPassword_ReturnsMinimumLengthMessage()
    {
        // Arrange
        var request = RequestWith(Emoji(14));

        // Act
        var errors = RegisterCustomerValidator.Validate(request);

        // Assert
        Assert.Equal([TooShort], errors["password"]);
    }

    [Theory]
    [InlineData(129)]
    [InlineData(1000)]
    public void Validate_TooLongPassword_ReturnsMaximumLengthMessage(int length)
    {
        // Arrange
        var request = RequestWith(Mixed(length));

        // Act
        var errors = RegisterCustomerValidator.Validate(request);

        // Assert
        Assert.Equal(["password"], errors.Keys);
        Assert.Equal([TooLong], errors["password"]);
    }

    [Theory]
    [InlineData("zzzzzzzzzzzzzzz")] // 15
    [InlineData("111111111111111")]
    [InlineData("zzzzzzzzzzzzzzzzzzzz")]
    [InlineData("🔐🔐🔐🔐🔐🔐🔐🔐🔐🔐🔐🔐🔐🔐🔐")] // 15 identical emoji
    public void Validate_PasswordOfOneRepeatedCharacter_ReturnsTooWeakMessage(string password)
    {
        // Arrange
        var request = RequestWith(password);

        // Act
        var errors = RegisterCustomerValidator.Validate(request);

        // Assert
        Assert.Equal(["password"], errors.Keys);
        Assert.Equal([TooWeak], errors["password"]);
    }

    // The CPF (11 or 14 characters) is below the 15-character minimum, so "equal to CPF" can no longer be reached
    // (the length message wins); the rule stays in the validator and only the e-mail cases are exercised here.
    [Theory]
    [InlineData("ana@example.com", "ana@example.com")]
    [InlineData("ana@example.com", "ANA@Example.COM")]
    [InlineData("ana@example.com", "  ana@example.com  ")]
    public void Validate_PasswordEqualToEmail_ReturnsIdentityMessage(string email, string password)
    {
        // Arrange
        Assert.Equal(15, password.Trim().Length);
        var request = RequestWith(password, email);

        // Act
        var errors = RegisterCustomerValidator.Validate(request);

        // Assert
        Assert.Equal(["password"], errors.Keys);
        Assert.Equal([SameAsIdentity], errors["password"]);
    }

    [Theory]
    [InlineData("52998224725")]
    [InlineData("529.982.247-25")]
    public void Validate_PasswordEqualToCpf_ReturnsMinimumLengthMessageFirst(string password)
    {
        // Arrange
        var request = RequestWith(password);

        // Act
        var errors = RegisterCustomerValidator.Validate(request);

        // Assert
        Assert.Equal([TooShort], errors["password"]);
    }

    [Fact]
    public void Validate_PasswordContainingEmailButNotEqual_ReturnsNoErrors()
    {
        // Arrange
        var request = RequestWith("ana@example.com-2026");

        // Act
        var errors = RegisterCustomerValidator.Validate(request);

        // Assert
        Assert.Empty(errors);
    }

    [Fact]
    public void Validate_MissingPassword_KeepsExistingRequiredMessage()
    {
        // Arrange
        var request = RequestWith(null);

        // Act
        var errors = RegisterCustomerValidator.Validate(request);

        // Assert
        Assert.Equal(["Senha é obrigatória."], errors["password"]);
    }

    [Theory]
    [InlineData("1234567")]
    [InlineData("Zq9!")]
    [InlineData("aaaaaaaaaaaaaaa")]
    [InlineData("ana@example.com")]
    [InlineData("qazwsxedcrfvtgb")]
    [InlineData("52998224725")]
    [InlineData("529.982.247-25")]
    public void Validate_InvalidPassword_NoMessageEchoesThePassword(string password)
    {
        // Arrange
        var request = RequestWith(password);

        // Act
        var errors = RegisterCustomerValidator.Validate(request);

        // Assert
        Assert.NotEmpty(errors["password"]);
        Assert.All(errors.Values.SelectMany(m => m), m => Assert.DoesNotContain(password, m));
    }

    [Fact]
    public void Validate_TooLongPassword_NoMessageEchoesThePassword()
    {
        // Arrange
        var password = Mixed(200);
        var request = RequestWith(password);

        // Act
        var errors = RegisterCustomerValidator.Validate(request);

        // Assert
        Assert.NotEmpty(errors["password"]);
        Assert.All(errors.Values.SelectMany(m => m), m => Assert.DoesNotContain(password, m));
    }

    // Entries taken from the 15+ character list (grep -ixF confirms they are in it).
    [Theory]
    [InlineData("123456789123456789")]
    [InlineData("qazwsxedcrfvtgb")]
    [InlineData("QAZWSXEDCRFVTGB")]
    [InlineData("1qaz2wsx3edc4rfv")]
    public void Validate_CommonPassword_ReturnsTooCommonMessage(string password)
    {
        // Arrange
        var request = RequestWith(password);

        // Act
        var errors = RegisterCustomerValidator.Validate(request);

        // Assert
        Assert.Equal(["password"], errors.Keys);
        Assert.Equal([TooCommon], errors["password"]);
    }

    [Fact]
    public void Validate_CommonPasswordThatEqualsEmail_ReportsCommonBeforeIdentity()
    {
        // Arrange: order is required, length, weak, common, identity
        var request = RequestWith("qazwsxedcrfvtgb", email: "qazwsxedcrfvtgb");

        // Act
        var errors = RegisterCustomerValidator.Validate(request);

        // Assert
        Assert.Equal([TooCommon], errors["password"]);
    }

    [Fact]
    public void Validate_FifteenRunesThatNormalizeToFourteen_ReturnsMinimumLengthMessage()
    {
        // Arrange: 13 letters + "e" + combining acute = 15 runes, NFC makes it 14
        var password = "abcdefghijklme\u0301";
        Assert.Equal(15, password.EnumerateRunes().Count());
        var request = RequestWith(password);

        // Act
        var errors = RegisterCustomerValidator.Validate(request);

        // Assert
        Assert.Equal([TooShort], errors["password"]);
    }

    [Fact]
    public void Validate_SixteenRunesThatNormalizeToFifteen_ReturnsNoErrors()
    {
        // Arrange
        var password = "abcdefghijklmne\u0301";
        Assert.Equal(16, password.EnumerateRunes().Count());
        var request = RequestWith(password);

        // Act
        var errors = RegisterCustomerValidator.Validate(request);

        // Assert
        Assert.Empty(errors);
    }

    // NFC does not fold compatibility characters: unlike NFKC, fullwidth letters stay distinct from the ASCII entry.
    [Fact]
    public void Validate_FullwidthVersionOfCommonPassword_IsNotFoldedAndStaysValid()
    {
        // Arrange: fullwidth "qazwsxedcrfvtgb" (15 runes)
        var password = "ｑａｚｗｓｘｅｄｃｒｆｖｔｇｂ";
        Assert.Equal(15, password.EnumerateRunes().Count());
        var request = RequestWith(password);

        // Act
        var errors = RegisterCustomerValidator.Validate(request);

        // Assert
        Assert.Empty(errors);
    }

    [Theory]
    [InlineData(20_000)]
    [InlineData(1_000_000)]
    public void Validate_HugePassword_ReturnsMaximumLengthMessageOnly(int length)
    {
        // Arrange
        var request = RequestWith(Mixed(length));

        // Act
        var errors = RegisterCustomerValidator.Validate(request);

        // Assert
        Assert.Equal([TooLong], errors["password"]);
    }

    // Documented behavior: heart + variation selector counts as 2 runes, so 8 of them are 16 runes,
    // pass the length rule, and alternate runes so the weak check does not fire.
    [Fact]
    public void Validate_EightHeartsWithVariationSelector_IsAcceptedByLengthAndNotWeak()
    {
        // Arrange
        var password = string.Concat(Enumerable.Repeat("\u2764\uFE0F", 8));
        Assert.Equal(16, password.EnumerateRunes().Count());
        var request = RequestWith(password);

        // Act
        var errors = RegisterCustomerValidator.Validate(request);

        // Assert
        Assert.Empty(errors);
    }
}
