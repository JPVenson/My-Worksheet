using System.Collections.Generic;
using Morestachio;
using Morestachio.Document.Contracts;
using Morestachio.Document.Custom;
using Morestachio.Framework.Expression;
using Morestachio.Framework.Expression.Parser;
using Morestachio.Framework.Tokenizing;

namespace MyWorksheet.Website.Server.Services.Reporting.CustomDocuments;

public class XRechnungDocumentItemProvider : TagDocumentItemProviderBase
{
    // Prefixed with # so it does not swallow calls to the global "XRechnung" formatter.
    private const string TagName = "#XRechnung";
    private const string ExpressionOption = "EXPRESSION";

    public XRechnungDocumentItemProvider()
        : base(TagName)
    {
    }

    /// <inheritdoc />
    public override IEnumerable<TokenPair> Tokenize(TokenInfo token, ParserOptions options)
    {
        var expression = token.Token.Remove(0, TagName.Length).Trim();
        yield return new TokenPair(TagName,
            token.Token,
            token.Location,
            new ITokenOption[]
            {
                new TokenOption(ExpressionOption, ExpressionParser.ParseExpression(expression, token.TokenizerContext).Expression)
            });
    }

    /// <inheritdoc />
    public override IDocumentItem CreateDocumentItem(string tagKeyword, string value, TokenPair token, ParserOptions options, IEnumerable<ITokenOption> tagCreationOptions)
    {
        return new XRechnungDocumentItem(token.TokenRange,
            token.FindOption<IMorestachioExpression>(ExpressionOption),
            tagCreationOptions);
    }
}
