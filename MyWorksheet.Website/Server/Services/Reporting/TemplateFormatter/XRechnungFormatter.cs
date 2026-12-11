using System;
using System.Threading.Tasks;
using Morestachio.Helper;
using Microsoft.Extensions.DependencyInjection;
using MyWorksheet.Website.Server.Services.Templating.XRechnung;
using MyWorksheet.Website.Shared.ViewModels.ApiResultModels.Address;
using System.Text;
using Morestachio.Formatter.Framework;
using Morestachio.Formatter.Framework.Attributes;
using Probis.ZUGFeRD;
using Morestachio.Formatter.Framework.Converter;
using System.IO;

namespace MyWorksheet.Website.Server.Services.Reporting.TemplateFormatter;

public class XRechnungFormatter
{
    [MorestachioGlobalFormatter("XRechnung", "Generates an XRechnung result")]
    public static async Task<InvoiceDescriptor> GetXRechnungAsync(
        Guid worksheetId,
        // Optional so a missing address reaches the manager, which reports it, instead of failing as an unknown function.
        AddressModel sender = null,
        AddressModel receiver = null,
        DateTime? date = null,
        string additionalInfos = null,
        // Has to be last, otherwise Morestachio assigns the optional template arguments to the wrong parameters.
        [ExternalData] IXRechnungManager xRechnungManager = null)
    {
        return await xRechnungManager
            .GenerateXRechnung(worksheetId, sender, receiver, date, additionalInfos)
            .ConfigureAwait(false);
    }

    [MorestachioFormatter("ToXML", "Displays an XRechnung as XML")]
    public static string AsXml(InvoiceDescriptor invoice)
    {
        InvoiceFormatOptions options = InvoiceOptionsBuilder
            .Create()
            .EnableXmlComments(true)
            .AutomaticallyCleanInvalidCharacters()
            .UseRecommendedDefaults()
            .Build();
        var stream = new MemoryStream();
        invoice.Save(stream, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.CII, options);
        return stream.Stringify(true, Encoding.UTF8);
    }
}