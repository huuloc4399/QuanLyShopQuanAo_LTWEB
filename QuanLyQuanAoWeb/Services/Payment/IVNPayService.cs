using Microsoft.AspNetCore.Http;
using QuanLyQuanAoWeb.Models;

namespace QuanLyQuanAoWeb.Services.Payment
{
    public interface IVNPayService
    {
        bool IsDemoMode { get; }
        string CreatePaymentUrl(Order order, Models.Payment payment, HttpContext httpContext);
        string CreateMockCallbackUrl(Order order, Models.Payment payment, bool isSuccess, string bankCode, HttpContext httpContext);
        PaymentCallbackResult ProcessCallback(IQueryCollection query);
        PaymentCallbackResult ProcessIpn(IQueryCollection query);
    }
}
