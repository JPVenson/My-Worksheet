using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using System.Threading.Tasks;
using Morestachio.Document;
using Morestachio.Document.Contracts;
using Morestachio.Document.Items.Base;
using Morestachio.Document.Visitor;
using Morestachio.Framework.Context;
using Morestachio.Framework.Expression;
using Morestachio.Framework.IO;
using Morestachio.Framework.Tokenizing;
using Morestachio.Parsing.ParserErrors;
using MyWorksheet.Website.Server.Services.Reporting.Morestachio;
using Probis.ZUGFeRD;

namespace MyWorksheet.Website.Server.Services.Reporting.CustomDocuments;

public class XRechnungDocumentItem : ExpressionDocumentItemBase
{
    /// <inheritdoc />
    public XRechnungDocumentItem(in TextRange location, IMorestachioExpression expression, IEnumerable<ITokenOption> tagCreationOptions)
        : base(in location, expression, tagCreationOptions)
    {
    }

    /// <inheritdoc />
    public XRechnungDocumentItem(SerializationInfo info, StreamingContext c) : base(info, c)
    {
    }

    /// <inheritdoc />
    public override async ValueTask<IEnumerable<DocumentItemExecution>> Render(IByteCounterStream outputStream,
        ContextObject context,
        ScopeData scopeData)
    {
        var invoiceDescriptor = (InvoiceDescriptor)(await MorestachioExpression.GetValue(context, scopeData)).Value;
        var userContext = scopeData.ParserOptions.Formatters.Services.GetRequiredService<UserContext>();
        userContext.XRechnungEmbed = invoiceDescriptor;
        return [];
    }

    /// <inheritdoc />
    public override void Accept(IDocumentItemVisitor visitor)
    {
        visitor.Visit(this);
    }
}
