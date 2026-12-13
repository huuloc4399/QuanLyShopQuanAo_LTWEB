using Microsoft.AspNetCore.Http;
using QuanLyQuanAoWeb.Models;

namespace QuanLyQuanAoWeb.Services.Payment
{
    public interface IMoMoService
    {
        bool IsDemoMode { get; }
        Task<(bool Success, string? PayUrl, string? Message)> CreatePaymentAsync(Order order, Models.Payment payment, HttpContext httpContext);
        string CreateMockCallbackUrl(Order order, Models.Payment payment, bool isSuccess, HttpContext httpContext);
        PaymentCallbackResult ProcessCallback(IQueryCollection query);
        PaymentCallbackResult ProcessIpn(MoMoIpnRequest request);
    }
}
