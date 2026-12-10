using System;
using System.Threading.Tasks;
using Morestachio.Helper;
using Microsoft.Extensions.DependencyInjection;
using MyWorksheet.Website.Server.Services.Templating.XRechnung;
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
    public static async Task<InvoiceDescriptor> GetXRechnungAsync(Guid worksheetId, [ExternalData] IXRechnungManager xRechnungManager)
    {
        return await xRechnungManager.GenerateXRechnung(worksheetId).ConfigureAwait(false);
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