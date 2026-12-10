using System;
using System.Collections.Generic;

namespace MyWorksheet.Website.Server.Models;

public partial class PaymentInfo : IUserRelation
{
    public Guid PaymentInfoId { get; set; }

    public string PaymentType { get; set; }

    public string PaymentDisclaimer { get; set; }

    public int? PaymentTarget { get; set; }

    /// <summary>VAT identification number of the invoicing party.</summary>
    public string VatId { get; set; }

    /// <summary>National tax number of the invoicing party.</summary>
    public string TaxNumber { get; set; }

    /// <summary>Name of the account holder.</summary>
    public string AccountName { get; set; }

    public string Iban { get; set; }

    public string Bic { get; set; }

    public string BankName { get; set; }

    public Guid IdAppUser { get; set; }

    public virtual AppUser IdAppUserNavigation { get; set; }

    public virtual ICollection<PaymentInfoContent> PaymentInfoContents { get; set; } = [];

    public virtual ICollection<Project> Projects { get; set; } = [];
}
