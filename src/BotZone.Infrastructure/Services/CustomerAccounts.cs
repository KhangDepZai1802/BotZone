using System.Net.Mail;
using System.Text.Json;
using System.Text.RegularExpressions;
using BotZone.Contracts;
using BotZone.Infrastructure.Data.Entities;
namespace BotZone.Infrastructure.Services;

/// <summary>Customers an employee adds at the counter or on the phone (D157).</summary>
internal static class CustomerAccounts
{
    // Every account needs a unique email. A customer who gives none gets an internal address nobody can receive mail at;
    // it is never shown or printed.
    const string Internal = "@khach.botzone.local";
    /// <summary>SQL for an email column that hides the internal address.</summary>
    public static string Email(string column) => $"CASE WHEN {column} LIKE '%{Internal}' THEN '' ELSE {column} END";
    const string Digits = @"regexp_replace(regexp_replace({0},'\D','','g'),'^84','0')";

    public static async Task<object> Create(SqlStore sql, Actor staff, JsonElement input)
    {
        Access.Require(staff, "owner", "order_staff");
        string name = input.Text("name").Trim(), phone = input.Text("phone").Trim(), email = input.Text("email", "").Trim();
        Access.Ensure(name.Length is >= 2 and <= 100, "VALIDATION_ERROR", "Tên phải có 2–100 ký tự.", 400);
        var digits = Regex.Replace(Regex.Replace(phone, @"[\s()+.\-]", ""), "^84", "0");
        Access.Ensure(phone.Length <= 20 && Regex.IsMatch(digits, "^[0-9]{9,15}$"), "VALIDATION_ERROR", "Số điện thoại phải có 9–15 chữ số.", 400);
        Access.Ensure(email.Length == 0 || email.Length <= 254 && MailAddress.TryCreate(email, out var parsed) && string.Equals(parsed.Address, email, StringComparison.OrdinalIgnoreCase)
            && !email.EndsWith(Internal, StringComparison.OrdinalIgnoreCase), "VALIDATION_ERROR", "Email không hợp lệ.", 400);
        // One phone number, one customer: the order must land in the history the customer already has.
        var known = await sql.Optional($"SELECT display_name FROM customer_profiles WHERE {string.Format(Digits, "phone")}=$1 ORDER BY user_id LIMIT 1", digits);
        Access.Ensure(known is null, "CUSTOMER_EXISTS", $"Số điện thoại này là của khách {known?.S("display_name")}. Hãy tìm và chọn khách đó.");
        if (email.Length > 0)
            Access.Ensure(await sql.Optional("SELECT id FROM \"user\" WHERE normalized_email=$1", email.ToUpperInvariant()) is null, "EMAIL_IN_USE", "Email đã được sử dụng.");
        var id = Guid.NewGuid().ToString();
        var address = email.Length > 0 ? email : $"{id}{Internal}";
        var now = DateTime.UtcNow;
        // No password: a customer who gave an email opens the account on the web with "Forgot password".
        sql.Db.Add(new User
        {
            Id = id, Name = name, Email = address, UserName = address, NormalizedEmail = address.ToUpperInvariant(), NormalizedUserName = address.ToUpperInvariant(),
            PhoneNumber = phone, SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString(), LockoutEnabled = true, PasswordResetRequired = true, CreatedAt = now, UpdatedAt = now
        });
        await sql.Db.SaveChangesAsync(sql.Token);
        await sql.Exec("INSERT INTO customer_profiles(user_id,display_name,phone) VALUES($1,$2,$3);INSERT INTO store_credit_accounts(user_id) VALUES($1);INSERT INTO loyalty_accounts(user_id) VALUES($1)", id, name, phone);
        return new { customerId = id, name, phone, email };
    }
}
