using System.Globalization;
using TuitionDesk.Api.Models;

namespace TuitionDesk.Api.Services;

public static class MessageText
{
    private static readonly string[] HiMonths =
        ["जनवरी", "फ़रवरी", "मार्च", "अप्रैल", "मई", "जून", "जुलाई", "अगस्त", "सितंबर", "अक्टूबर", "नवंबर", "दिसंबर"];

    private static string MonthName(int m, string lang) =>
        lang == "hi" ? HiMonths[m - 1] : CultureInfo.GetCultureInfo("en-IN").DateTimeFormat.GetMonthName(m);

    private static string Rupees(decimal amount) =>
        "₹" + amount.ToString("#,##0", CultureInfo.GetCultureInfo("en-IN"));

    /// One message per parent, covering every pending fee of all their children.
    public static string FeeReminder(string lang, string parentName, IReadOnlyList<FeeRecord> fees, string tuitionName)
    {
        var students = string.Join(lang == "hi" ? " और " : " and ",
            fees.Select(f => f.Student!.Name).Distinct());
        var months = string.Join(", ",
            fees.OrderBy(f => f.Year).ThenBy(f => f.Month).Select(f => MonthName(f.Month, lang)).Distinct());
        var due = Rupees(fees.Sum(f => f.Amount - f.PaidAmount));
        var parent = string.IsNullOrWhiteSpace(parentName) ? "" : " " + parentName;

        return lang == "hi"
            ? $"नमस्ते{parent} जी, {students} की {months} की फीस {due} बाकी है। कृपया सुविधा अनुसार जमा करें। अगर फीस दे दी है तो यह मैसेज अनदेखा करें। — {tuitionName}"
            : $"Hello{parent}, the fee of {due} for {students} ({months}) is pending. Please pay when convenient. If already paid, please ignore this message. — {tuitionName}";
    }

    public static string Receipt(string lang, string studentName, decimal amount, int month, string tuitionName) =>
        lang == "hi"
            ? $"धन्यवाद! {studentName} की {MonthName(month, lang)} की फीस {Rupees(amount)} मिल गई है। — {tuitionName}"
            : $"Thank you! Received {Rupees(amount)} for {studentName}'s {MonthName(month, lang)} fee. — {tuitionName}";
}
