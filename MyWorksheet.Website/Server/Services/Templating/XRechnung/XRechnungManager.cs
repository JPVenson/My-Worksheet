using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Morestachio.Helper;
using MyWorksheet.Website.Server.Models;
using MyWorksheet.Website.Shared.ViewModels.ApiResultModels.Address;
using Probis.ZUGFeRD;
using Probis.ZUGFeRD.PDF;
using ServiceLocator.Attributes;

namespace MyWorksheet.Website.Server.Services.Templating.XRechnung;

public interface IXRechnungManager
{
    Task<byte[]> EmbedXRechnung(byte[] bytes, InvoiceDescriptor xRechnungEmbed);

    /// <summary>
    ///     Generates the XRechnung of a worksheet.
    /// </summary>
    /// <param name="worksheetId">The worksheet to invoice.</param>
    /// <param name="sender">The address of the seller, as printed on the invoice.</param>
    /// <param name="receiver">The address of the buyer, as printed on the invoice.</param>
    /// <param name="date">Overrides the invoice date. Defaults to today.</param>
    /// <param name="additionalInfos">Added as an additional note.</param>
    Task<InvoiceDescriptor> GenerateXRechnung(
        Guid worksheetId,
        AddressModel sender,
        AddressModel receiver,
        DateTime? date = null,
        string additionalInfos = null);
}

[SingletonService(typeof(IXRechnungManager))]
public class XRechnungManager : IXRechnungManager
{
    // Must match the wording of the report template, as the XML has to agree with the visible PDF.
    private const string ServiceLineName = "Arbeitsleistungen nach Projektvertragsbeschreibung";

    private static readonly string[] IbanNames = ["IBAN"];
    private static readonly string[] BicNames = ["BIC", "SWIFT"];
    private static readonly string[] AccountNameNames = ["ACCOUNT NAME", "ACCOUNT HOLDER", "KONTOINHABER", "INHABER"];
    private static readonly string[] BankNameNames = ["BANK NAME", "BANK", "KREDITINSTITUT"];
    private static readonly string[] VatIdNames = ["VAT ID", "VAT NUMBER", "UST-ID", "USTID", "UMSATZSTEUER-ID", "UMSATZSTEUERID", "UST.-ID", "UST ID", "VATIN", "VAT NO"];
    private static readonly string[] TaxNumberNames = ["TAX NUMBER", "TAX ID", "STEUERNUMMER", "STEUER-NR", "ST.-NR", "STNR", "TAX NO"];
    private static readonly string[] KnownPaymentFieldNames =
        [.. IbanNames, .. BicNames, .. AccountNameNames, .. BankNameNames, .. VatIdNames, .. TaxNumberNames];

    private readonly IDbContextFactory<MyworksheetContext> _dbContextFactory;

    public XRechnungManager(IDbContextFactory<MyworksheetContext> dbContextFactory)
    {
        _dbContextFactory = dbContextFactory;
    }

    public async Task<byte[]> EmbedXRechnung(byte[] bytes, InvoiceDescriptor xRechnungEmbed)
    {
        using var inputPdfStream = new MemoryStream(bytes);
        using var outputPdfStream = new MemoryStream();
        await InvoicePdfProcessor
            .SaveToPdfAsync(outputPdfStream, 
                ZUGFeRDVersion.Version23, 
                Profile.XRechnung, 
                ZUGFeRDFormats.CII, 
                inputPdfStream, 
                xRechnungEmbed)
                .ConfigureAwait(false);
        outputPdfStream.Seek(0, SeekOrigin.Begin);
        return outputPdfStream.ToArray();
    }

    public async Task<InvoiceDescriptor> GenerateXRechnung(
        Guid worksheetId,
        AddressModel sender,
        AddressModel receiver,
        DateTime? date = null,
        string additionalInfos = null)
    {
        if (sender == null)
        {
            throw new InvalidOperationException($"No sender address was given for worksheet '{worksheetId}'.");
        }

        if (receiver == null)
        {
            throw new InvalidOperationException($"No receiver address was given for worksheet '{worksheetId}'.");
        }

        await using var db = await _dbContextFactory.CreateDbContextAsync().ConfigureAwait(false);

        var worksheet = await db.Worksheets
            .AsNoTracking()
            .AsSplitQuery()
            .Include(e => e.WorksheetItems)
                .ThenInclude(e => e.IdProjectItemRateNavigation)
            .Include(e => e.WorksheetAsserts)
            .Include(e => e.IdProjectNavigation)
                .ThenInclude(e => e.IdCreatorNavigation)
                    .ThenInclude(e => e.IdCountryNavigation)
            .Include(e => e.IdProjectNavigation)
                .ThenInclude(e => e.IdOrganisationNavigation)
                    .ThenInclude(e => e.IdParentOrganisationNavigation)
            .Include(e => e.IdProjectNavigation)
                .ThenInclude(e => e.IdPaymentConditionNavigation)
                    .ThenInclude(e => e.PaymentInfoContents)
            .FirstOrDefaultAsync(e => e.WorksheetId == worksheetId)
            .ConfigureAwait(false);

        if (worksheet == null)
        {
            throw new InvalidOperationException($"Worksheet '{worksheetId}' was not found.");
        }

        var project = worksheet.IdProjectNavigation
            ?? throw new InvalidOperationException($"Worksheet '{worksheetId}' has no project.");
        var sellerUser = project.IdCreatorNavigation
            ?? throw new InvalidOperationException($"Project '{project.ProjectId}' has no creator.");
        var buyer = project.IdOrganisationNavigation
            ?? throw new InvalidOperationException($"Project '{project.ProjectId}' has no buyer organisation.");
        // The receiver can be the address of the parent organisation, then its name and id have to be used as well.
        if (receiver.AddressId != buyer.IdAddress
            && receiver.AddressId == buyer.IdParentOrganisationNavigation?.IdAddress)
        {
            buyer = buyer.IdParentOrganisationNavigation;
        }

        var invoiceNumber = Clean(worksheet.No);
        if (invoiceNumber == null)
        {
            throw new InvalidOperationException($"Worksheet '{worksheetId}' has no invoice number.");
        }

        // Same default as the DateOfCreation printed by the worksheet report.
        var invoiceDate = (date ?? DateTime.UtcNow).Date;
        var workItems = worksheet.WorksheetItems.Where(e => !e.Hidden).ToArray();
        var serviceDates = workItems
            .Select(e => ToLocalDate(e.DateOfAction, e.DateOfActionOffset))
            .DefaultIfEmpty(invoiceDate)
            .ToArray();
        var dueDate = worksheet.InvoiceDueDate.HasValue
            ? ToLocalDate(worksheet.InvoiceDueDate.Value, worksheet.InvoiceDueDateOffset)
            : (DateTime?)null;
        var currency = GetCurrency(worksheet, sellerUser);

        var invoice = InvoiceDescriptor.CreateInvoice(
            invoiceNumber,
            invoiceDate,
            currency,
            invoiceNumber);
        invoice.Type = InvoiceType.PartialInvoice;
        invoice.BusinessProcess = "urn:fdc:peppol.eu:2017:poacc:billing:01:1.0";
        invoice.ReferenceOrderNo = Clean(project.ProjectReference);
        // The worksheet period can end in the future, so only use the days that were actually worked.
        invoice.ActualDeliveryDate = serviceDates.Max();
        invoice.BillingPeriodStart = serviceDates.Min();
        invoice.BillingPeriodEnd = serviceDates.Max();

        AddNote(invoice, worksheet.ServiceDescription);
        AddNote(invoice, project.IdPaymentConditionNavigation?.PaymentDisclaimer);
        AddNote(invoice, additionalInfos);

        SetBuyer(invoice, buyer, receiver);
        SetSeller(invoice, sellerUser, sender);

        var lines = new List<InvoiceLine>();
        var itemsByRate = workItems
            .GroupBy(e => e.IdProjectItemRate)
            .OrderBy(e => e.Key);

        foreach (var itemGroup in itemsByRate)
        {
            var rate = itemGroup.First().IdProjectItemRateNavigation
                ?? throw new InvalidOperationException($"Rate '{itemGroup.Key}' is missing for worksheet '{worksheetId}'.");
            var quantity = Math.Round(
                itemGroup.Sum(e => e.ToTime - e.FromTime) / 60m,
                2,
                MidpointRounding.AwayFromZero);
            var lineTotal = Math.Round(quantity * rate.Rate, 2, MidpointRounding.AwayFromZero);
            var firstDate = itemGroup.Min(e => ToLocalDate(e.DateOfAction, e.DateOfActionOffset));
            var lastDate = itemGroup.Max(e => ToLocalDate(e.DateOfAction, e.DateOfActionOffset));
            var comments = itemGroup
                .Select(e => Clean(e.Comment))
                .Where(e => e != null)
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            var description = comments.Length > 0
                ? string.Join(Environment.NewLine, comments)
                : null;

            invoice.AddTradeLineItem(
                lineID: (lines.Count + 1).ToString(CultureInfo.InvariantCulture),
                name: ServiceLineName,
                netUnitPrice: rate.Rate,
                unitCode: QuantityCodes.HUR,
                description: description,
                billedQuantity: quantity,
                lineTotalAmount: lineTotal,
                taxType: TaxTypes.VAT,
                categoryCode: TaxCategoryCodes.S,
                taxPercent: rate.TaxRate,
                billingPeriodStart: firstDate,
                billingPeriodEnd: lastDate);
            lines.Add(new InvoiceLine(lineTotal, rate.TaxRate));
        }

        foreach (var assertion in worksheet.WorksheetAsserts)
        {
            var lineTotal = Math.Round(assertion.Value, 2, MidpointRounding.AwayFromZero);
            invoice.AddTradeLineItem(
                lineID: (lines.Count + 1).ToString(CultureInfo.InvariantCulture),
                name: Clean(assertion.Name),
                netUnitPrice: lineTotal,
                unitCode: QuantityCodes.C62,
                description: Clean(assertion.Description),
                billedQuantity: 1m,
                lineTotalAmount: lineTotal,
                taxType: TaxTypes.VAT,
                categoryCode: TaxCategoryCodes.S,
                taxPercent: assertion.Tax);
            lines.Add(new InvoiceLine(lineTotal, assertion.Tax));
        }

        if (lines.Count == 0)
        {
            throw new InvalidOperationException($"Worksheet '{worksheetId}' has no invoiceable lines.");
        }

        var netTotal = lines.Sum(e => e.NetAmount);
        var taxTotal = 0m;
        foreach (var taxGroup in lines.GroupBy(e => e.TaxRate).OrderBy(e => e.Key))
        {
            var basisAmount = taxGroup.Sum(e => e.NetAmount);
            var taxAmount = Math.Round(basisAmount * taxGroup.Key / 100m, 2, MidpointRounding.AwayFromZero);
            invoice.AddApplicableTradeTax(
                basisAmount,
                taxGroup.Key,
                taxAmount,
                TaxTypes.VAT,
                TaxCategoryCodes.S);
            taxTotal += taxAmount;
        }

        var grossTotal = netTotal + taxTotal;
        invoice.SetTotals(netTotal, 0m, 0m, netTotal, taxTotal, grossTotal, 0m, grossTotal);
        invoice.PaymentReference = invoiceNumber;
        AddPaymentInformation(invoice, project.IdPaymentConditionNavigation, dueDate);
        return invoice;
    }
    
    private static void SetBuyer(InvoiceDescriptor invoice, Organisation buyer, AddressModel address)
    {
        invoice.SetBuyer(
            FirstNonEmpty(address.CompanyName, buyer.Name),
            Clean(address.ZipCode),
            Clean(address.City),
            JoinStreet(address),
            ParseCountry(address.Country),
            Clean(buyer.SharedId));
        var email = Clean(address.Email);
        invoice.SetBuyerContact(
            JoinName(address),
            emailAddress: email,
            phoneno: Clean(address.Phone));
        if (email != null)
        {
            invoice.SetBuyerElectronicAddress(email, ElectronicAddressSchemeIdentifiers.ElectronicMailSmtp);
        }
    }

    private static void SetSeller(InvoiceDescriptor invoice, AppUser seller, AddressModel address)
    {
        invoice.SetSeller(
            FirstNonEmpty(address.CompanyName, JoinName(address), seller.ContactName, seller.Username),
            Clean(address.ZipCode),
            Clean(address.City),
            JoinStreet(address),
            ParseCountry(address.Country) ?? ParseCountry(seller.IdCountryNavigation?.RegionShortName));
        var email = FirstNonEmpty(address.Email, seller.Email);
        invoice.SetSellerContact(
            FirstNonEmpty(JoinName(address), seller.ContactName, seller.Username),
            emailAddress: email,
            phoneno: Clean(address.Phone));
        if (email != null)
        {
            invoice.SetSellerElectronicAddress(email, ElectronicAddressSchemeIdentifiers.ElectronicMailSmtp);
        }
    }

    private static void AddNote(InvoiceDescriptor invoice, string note)
    {
        note = Clean(note);
        if (note != null)
        {
            invoice.AddNote(note);
        }
    }

    private static void AddPaymentInformation(InvoiceDescriptor invoice, PaymentInfo payment, DateTime? dueDate)
    {
        if (payment == null)
        {
            invoice.SetPaymentMeans(PaymentMeansTypeCodes.InstrumentNotDefined);
            if (dueDate.HasValue)
            {
                invoice.AddTradePaymentTerms(GetPaymentTermsText(dueDate, null), dueDate.Value);
            }

            return;
        }

        var contents = payment.PaymentInfoContents
            .Where(e => !string.IsNullOrWhiteSpace(e.FieldName) && !string.IsNullOrWhiteSpace(e.FieldValue))
            .ToArray();
        // The named fields win, custom fields are only a fallback for entries created before they existed.
        var iban = FirstNonEmpty(payment.Iban, FindPaymentField(contents, IbanNames))?.Replace(" ", string.Empty);
        var bic = FirstNonEmpty(payment.Bic, FindPaymentField(contents, BicNames))?.Replace(" ", string.Empty);
        var accountName = FirstNonEmpty(payment.AccountName, FindPaymentField(contents, AccountNameNames));
        var bankName = FirstNonEmpty(payment.BankName, FindPaymentField(contents, BankNameNames));
        var vatId = FirstNonEmpty(payment.VatId, FindPaymentField(contents, VatIdNames))?.Replace(" ", string.Empty);
        var taxNumber = FirstNonEmpty(payment.TaxNumber, FindPaymentField(contents, TaxNumberNames));

        if (!string.IsNullOrWhiteSpace(vatId))
        {
            invoice.AddSellerTaxRegistration(vatId, TaxRegistrationSchemeID.VA);
        }

        if (!string.IsNullOrWhiteSpace(taxNumber))
        {
            invoice.AddSellerTaxRegistration(taxNumber, TaxRegistrationSchemeID.FC);
        }

        if (!string.IsNullOrWhiteSpace(iban))
        {
            invoice.SetPaymentMeans(PaymentMeansTypeCodes.SEPACreditTransfer);
            invoice.AddCreditorFinancialAccount(iban, bic ?? string.Empty, string.Empty, string.Empty, bankName ?? string.Empty, accountName ?? string.Empty);
        }
        else
        {
            invoice.SetPaymentMeans(PaymentMeansTypeCodes.InstrumentNotDefined);
        }

        var paymentDetails = string.Join("; ", contents
            .Where(e => !KnownPaymentFieldNames.Any(name => e.FieldName.Contains(name, StringComparison.OrdinalIgnoreCase)))
            .Select(e => (Name: Clean(e.FieldName), Value: Clean(e.FieldValue)))
            .Where(e => e.Value != null)
            .Select(e => $"{e.Name}: {e.Value}"));

        var paymentTerms = string.Join("; ", new[] { GetPaymentTermsText(dueDate, payment.PaymentTarget), Clean(paymentDetails) }
            .Where(e => e != null));
        invoice.AddTradePaymentTerms(
            FirstNonEmpty(paymentTerms, payment.PaymentType, "Payment terms"),
            dueDate,
            dueDays: payment.PaymentTarget);
    }

    private static string GetPaymentTermsText(DateTime? dueDate, int? paymentTarget)
    {
        if (dueDate.HasValue)
        {
            return $"Zahlbar bis {dueDate.Value.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)}";
        }

        return paymentTarget.HasValue
            ? $"Zahlbar innerhalb von {paymentTarget.Value.ToString(CultureInfo.InvariantCulture)} Tagen"
            : null;
    }

    private static string FindPaymentField(IEnumerable<PaymentInfoContent> contents, params string[] names)
    {
        return Clean(contents.FirstOrDefault(e => names.Any(name =>
                e.FieldName.Contains(name, StringComparison.OrdinalIgnoreCase)))?.FieldValue);
    }

    private static CurrencyCodes GetCurrency(Worksheet worksheet, AppUser seller)
    {
        var currency = worksheet.WorksheetItems
            .Where(e => !e.Hidden)
            .Select(e => e.IdProjectItemRateNavigation?.CurrencyType)
            .FirstOrDefault(e => !string.IsNullOrWhiteSpace(e))
            ?? seller.IdCountryNavigation?.Currency;

        return TryCurrency(currency, out var parsed) ? parsed : CurrencyCodes.EUR;
    }

    private static bool TryCurrency(string value, out CurrencyCodes currency)
    {
        if (!string.IsNullOrWhiteSpace(value) && Enum.TryParse(value.Trim(), true, out currency))
        {
            return true;
        }

        currency = CurrencyCodes.EUR;
        return false;
    }

    private static CountryCodes? ParseCountry(string country)
    {
        if (string.IsNullOrWhiteSpace(country))
        {
            return null;
        }

        return Enum.TryParse<CountryCodes>(country.Trim(), true, out var parsed) ? parsed : null;
    }

    private static DateTime ToLocalDate(DateTimeOffset value, short? offsetMinutes)
    {
        return value.UtcDateTime.AddMinutes(offsetMinutes ?? 0).Date;
    }

    private static string JoinStreet(AddressModel address)
    {
        return JoinNonEmpty(address.Street, address.StreetNo);
    }

    private static string JoinName(AddressModel address)
    {
        return JoinNonEmpty(address.FirstName, address.LastName);
    }

    private static string JoinNonEmpty(params string[] values)
    {
        return Clean(string.Join(" ", values.Select(Clean).Where(e => e != null)));
    }

    private static string FirstNonEmpty(params string[] values)
    {
        return values.Select(Clean).FirstOrDefault(e => e != null);
    }

    /// <summary>
    ///     Removes invisible characters (number ranges are rendered with a leading BOM) and
    ///     returns null for empty values and the "N/A" placeholder of default addresses.
    /// </summary>
    private static string Clean(string value)
    {
        value = value?.Replace("\uFEFF", string.Empty, StringComparison.Ordinal)
            .Replace("\u200B", string.Empty, StringComparison.Ordinal)
            .Trim();
        return string.IsNullOrEmpty(value) || value.Equals("N/A", StringComparison.OrdinalIgnoreCase)
            ? null
            : value;
    }

    private sealed record InvoiceLine(decimal NetAmount, decimal TaxRate);
}
