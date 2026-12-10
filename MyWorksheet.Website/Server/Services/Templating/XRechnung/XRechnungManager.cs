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
using Probis.ZUGFeRD;
using Probis.ZUGFeRD.PDF;
using ServiceLocator.Attributes;

namespace MyWorksheet.Website.Server.Services.Templating.XRechnung;

public interface IXRechnungManager
{
    Task<byte[]> EmbedXRechnung(byte[] bytes, InvoiceDescriptor xRechnungEmbed);
    Task<InvoiceDescriptor> GenerateXRechnung(Guid worksheetId);
}

[SingletonService(typeof(IXRechnungManager))]
public class XRechnungManager : IXRechnungManager
{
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
                Profile.Comfort, 
                ZUGFeRDFormats.CII, 
                inputPdfStream, 
                xRechnungEmbed)
                .ConfigureAwait(false);
        outputPdfStream.Seek(0, SeekOrigin.Begin);
        return outputPdfStream.ToArray();
    }

    public async Task<InvoiceDescriptor> GenerateXRechnung(Guid worksheetId)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync().ConfigureAwait(false);

        var worksheet = await db.Worksheets
            .AsNoTracking()
            .AsSplitQuery()
            .Include(e => e.WorksheetItems)
                .ThenInclude(e => e.IdProjectItemRateNavigation)
            .Include(e => e.WorksheetAsserts)
            .Include(e => e.IdProjectNavigation)
                .ThenInclude(e => e.IdCreatorNavigation)
                    .ThenInclude(e => e.IdAddressNavigation)
            .Include(e => e.IdProjectNavigation)
                .ThenInclude(e => e.IdCreatorNavigation)
                    .ThenInclude(e => e.IdCountryNavigation)
            .Include(e => e.IdProjectNavigation)
                .ThenInclude(e => e.IdOrganisationNavigation)
                    .ThenInclude(e => e.IdAddressNavigation)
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
        var sellerAddress = sellerUser.IdAddressNavigation
            ?? throw new InvalidOperationException($"Project creator '{sellerUser.AppUserId}' has no address.");
        var buyer = project.IdOrganisationNavigation
            ?? throw new InvalidOperationException($"Project '{project.ProjectId}' has no buyer organisation.");
        var buyerAddress = buyer.IdAddressNavigation
            ?? throw new InvalidOperationException($"Organisation '{buyer.OrganisationId}' has no address.");

        if (string.IsNullOrWhiteSpace(worksheet.No))
        {
            throw new InvalidOperationException($"Worksheet '{worksheetId}' has no invoice number.");
        }

        var invoiceDate = ToLocalDate(
            worksheet.EndTime ?? worksheet.StartTime,
            worksheet.EndTime.HasValue ? worksheet.EndTimeOffset : worksheet.StartTimeOffset);
        var dueDate = worksheet.InvoiceDueDate.HasValue
            ? ToLocalDate(worksheet.InvoiceDueDate.Value, worksheet.InvoiceDueDateOffset)
            : (DateTime?)null;
        var currency = GetCurrency(worksheet, sellerUser);

        var invoice = InvoiceDescriptor.CreateInvoice(
            worksheet.No,
            invoiceDate,
            currency,
            worksheet.No);
        invoice.BusinessProcess = "urn:fdc:peppol.eu:2017:poacc:billing:01:1.0";
        invoice.ReferenceOrderNo = project.ProjectReference;
        invoice.ActualDeliveryDate = invoiceDate;
        invoice.BillingPeriodStart = ToLocalDate(worksheet.StartTime, worksheet.StartTimeOffset);
        if (worksheet.EndTime.HasValue)
        {
            invoice.BillingPeriodEnd = ToLocalDate(worksheet.EndTime.Value, worksheet.EndTimeOffset);
        }

        SetBuyer(invoice, buyer, buyerAddress);
        SetSeller(invoice, sellerUser, sellerAddress);

        var lines = new List<InvoiceLine>();
        var itemsByRate = worksheet.WorksheetItems
            .Where(e => !e.Hidden)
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
                .Select(e => e.Comment)
                .Where(e => !string.IsNullOrWhiteSpace(e))
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            var description = comments.Length > 0
                ? string.Join(Environment.NewLine, comments)
                : worksheet.ServiceDescription;

            invoice.AddTradeLineItem(
                lineID: (lines.Count + 1).ToString(CultureInfo.InvariantCulture),
                name: rate.Name,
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
                name: assertion.Name,
                netUnitPrice: lineTotal,
                unitCode: QuantityCodes.C62,
                description: assertion.Description,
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
        invoice.PaymentReference = worksheet.No;
        AddPaymentInformation(invoice, project.IdPaymentConditionNavigation, dueDate);
        return invoice;
    }
    
    private static void SetBuyer(InvoiceDescriptor invoice, Organisation buyer, Address address)
    {
        invoice.SetBuyer(
            buyer.Name,
            address.ZipCode,
            address.City,
            JoinStreet(address),
            ParseCountry(address.Country),
            buyer.SharedId);
        invoice.SetBuyerContact(
            JoinName(address),
            emailAddress: address.EmailAddress,
            phoneno: address.Phone);
    }

    private static void SetSeller(InvoiceDescriptor invoice, AppUser seller, Address address)
    {
        invoice.SetSeller(
            FirstNonEmpty(address.CompanyName, seller.ContactName, seller.Username),
            address.ZipCode,
            address.City,
            JoinStreet(address),
            ParseCountry(address.Country) ?? ParseCountry(seller.IdCountryNavigation?.RegionShortName));
        invoice.SetSellerContact(
            FirstNonEmpty(JoinName(address), seller.ContactName, seller.Username),
            emailAddress: FirstNonEmpty(address.EmailAddress, seller.Email),
            phoneno: address.Phone);
    }

    private static void AddPaymentInformation(InvoiceDescriptor invoice, PaymentInfo payment, DateTime? dueDate)
    {
        if (payment == null)
        {
            if (dueDate.HasValue)
            {
                invoice.AddTradePaymentTerms("Due by", dueDate.Value);
            }

            return;
        }

        var contents = payment.PaymentInfoContents
            .Where(e => !string.IsNullOrWhiteSpace(e.FieldName) && !string.IsNullOrWhiteSpace(e.FieldValue))
            .ToArray();
        var iban = FindPaymentField(contents, "IBAN");
        var bic = FindPaymentField(contents, "BIC", "SWIFT");
        var accountName = FindPaymentField(contents, "ACCOUNT NAME", "ACCOUNT HOLDER", "KONTOINHABER", "INHABER");
        var bankName = FindPaymentField(contents, "BANK NAME", "BANK", "KREDITINSTITUT");
        var vatId = FindPaymentField(contents, "VAT ID", "VAT NUMBER", "UST-ID", "USTID", "UMSATZSTEUER-ID", "UMSATZSTEUERID");
        var taxNumber = FindPaymentField(contents, "TAX NUMBER", "TAX ID", "STEUERNUMMER");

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

        var disclaimer = string.Join("; ", contents
            .Where(e => e.FieldValue != iban && e.FieldValue != bic && e.FieldValue != accountName &&
                        e.FieldValue != bankName && e.FieldValue != vatId && e.FieldValue != taxNumber)
            .Select(e => $"{e.FieldName}: {e.FieldValue}"));
        if (!string.IsNullOrWhiteSpace(payment.PaymentDisclaimer))
        {
            disclaimer = string.IsNullOrWhiteSpace(disclaimer)
                ? payment.PaymentDisclaimer
                : $"{payment.PaymentDisclaimer}; {disclaimer}";
        }

        invoice.AddTradePaymentTerms(
            FirstNonEmpty(disclaimer, payment.PaymentType, "Payment terms"),
            dueDate,
            dueDays: payment.PaymentTarget);
    }

    private static string FindPaymentField(IEnumerable<PaymentInfoContent> contents, params string[] names)
    {
        return contents.FirstOrDefault(e => names.Any(name =>
                e.FieldName.Contains(name, StringComparison.OrdinalIgnoreCase)))?.FieldValue;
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

    private static string JoinStreet(Address address)
    {
        return string.IsNullOrWhiteSpace(address.StreetNo)
            ? address.Street
            : $"{address.Street} {address.StreetNo}".Trim();
    }

    private static string JoinName(Address address)
    {
        return string.Join(" ", new[] { address.FirstName, address.LastName }
            .Where(e => !string.IsNullOrWhiteSpace(e))).Trim();
    }

    private static string FirstNonEmpty(params string[] values)
    {
        return values.FirstOrDefault(e => !string.IsNullOrWhiteSpace(e));
    }

    private sealed record InvoiceLine(decimal NetAmount, decimal TaxRate);
}
