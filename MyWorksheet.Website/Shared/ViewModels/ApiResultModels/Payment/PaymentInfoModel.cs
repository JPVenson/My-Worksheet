using System;
using System.ComponentModel.DataAnnotations;
namespace MyWorksheet.Website.Shared.ViewModels.ApiResultModels.Payment;

public class PaymentInfoModel : ViewModelBase
{
    private string _paymentDisclaimer;
    private Guid _paymentInfoId;
    private string _paymentType;
    private int? _var;
    private string _vatId;
    private string _taxNumber;
    private string _accountName;
    private string _iban;
    private string _bic;
    private string _bankName;

    public int? PaymentTarget
    {
        get { return _var; }
        set { SetProperty(ref _var, value); }
    }

    public Guid PaymentInfoId
    {
        get { return _paymentInfoId; }
        set { SetProperty(ref _paymentInfoId, value); }
    }

    public string PaymentType
    {
        get { return _paymentType; }
        set { SetProperty(ref _paymentType, value); }
    }

    public string PaymentDisclaimer
    {
        get { return _paymentDisclaimer; }
        set { SetProperty(ref _paymentDisclaimer, value); }
    }

    [StringLength(50)]
    public string VatId
    {
        get { return _vatId; }
        set { SetProperty(ref _vatId, value); }
    }

    [StringLength(50)]
    public string TaxNumber
    {
        get { return _taxNumber; }
        set { SetProperty(ref _taxNumber, value); }
    }

    [StringLength(250)]
    public string AccountName
    {
        get { return _accountName; }
        set { SetProperty(ref _accountName, value); }
    }

    [StringLength(50)]
    public string Iban
    {
        get { return _iban; }
        set { SetProperty(ref _iban, value); }
    }

    [StringLength(50)]
    public string Bic
    {
        get { return _bic; }
        set { SetProperty(ref _bic, value); }
    }

    [StringLength(250)]
    public string BankName
    {
        get { return _bankName; }
        set { SetProperty(ref _bankName, value); }
    }

    public override Guid? GetModelIdentifier()
    {
        return PaymentInfoId;
    }
}