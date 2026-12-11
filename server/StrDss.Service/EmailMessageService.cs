using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using StrDss.Common;
using StrDss.Data;
using StrDss.Data.Repositories;
using StrDss.Model;
using StrDss.Service.HttpClients;
using System.Text;
using System.Text.Json;

namespace StrDss.Service
{
    public interface IEmailMessageService
    {
        Task<string> SendEmailAsync(EmailContent emailContent, CancellationToken cancellationToken);
    }

    internal class EmailMessageService : ServiceBase, IEmailMessageService
    {
        private readonly HttpClient _httpClient;
        private readonly IEmailMessageRepository _emailRepo;
        private readonly IConfiguration _config;
        private readonly IChesTokenApi _chesTokenApi;

        public EmailMessageService(ICurrentUser currentUser, IFieldValidatorService validator, IUnitOfWork unitOfWork, IHttpContextAccessor httpContextAccessor,
            IEmailMessageRepository emailRepo, IConfiguration config, IChesTokenApi chesTokenApi, HttpClient httpClient, ILogger<StrDssLogger> logger)
            : base(currentUser, validator, unitOfWork, httpContextAccessor, logger)
        {
            _emailRepo = emailRepo;
            _config = config;
            _httpClient = httpClient;
            _chesTokenApi = chesTokenApi;
            _logger = logger;
        }

        public async Task<string> SendEmailAsync(EmailContent emailContent, CancellationToken cancellationToken)
        {
            var env = _config.GetValue<string>("ENV_NAME") ?? "dev";

            if (env.ToLowerInvariant() != "prod") 
            {
                var nl = Environment.NewLine;
                emailContent.Subject = $"[{env.ToUpperInvariant()}] {emailContent.Subject}";
                emailContent.Body = $"<b>Kindly be advised that this is a test email.</b><br/><br/>{emailContent.Body}";
            }

            try
            {
                var token = await _chesTokenApi.GetTokenAsync(cancellationToken);
                var chesUrl = _config.GetValue<string>("CHES_URL") ?? "";

                if (_httpClient.DefaultRequestHeaders.Contains("Authorization"))
                {
                    _httpClient.DefaultRequestHeaders.Remove("Authorization");
                    _httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {token!.AccessToken}");
                }
                else
                {
                    _httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {token!.AccessToken}");
                }

                var jsonContent = emailContent.ToString();

                var httpContent = new StringContent(jsonContent, Encoding.UTF8, "application/json");

                var response = await _httpClient.PostAsync($"{chesUrl}/api/v1/email", httpContent, cancellationToken);
                if (response.IsSuccessStatusCode)
                {
                    _logger.LogInformation("Email sent successfully. Status code: {StatusCode}", (int)response.StatusCode);
                    var jsonResponse = await response.Content.ReadAsStringAsync(cancellationToken);
                    return ParseMsgIdFromJson(jsonResponse);
                }
                else
                {
                    _logger.LogError("Email send failed. Status code: {StatusCode}", (int)response.StatusCode);
                    throw new Exception($"Email send failed. Status code: {response.StatusCode}");
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError("Email send failed with exception type {ExceptionType}.", ex.GetType().Name);
                throw;
            }
        }
        private string ParseMsgIdFromJson(string jsonResponse)
        {
            using var document = JsonDocument.Parse(jsonResponse);

            var root = document.RootElement;

            if (!root.TryGetProperty("messages", out JsonElement messages) || !messages.EnumerateArray().Any())
            {
                return string.Empty; 
            }

            var msgId = messages.EnumerateArray().First().GetProperty("msgId").GetString();

            if (msgId == null)
            {
                return string.Empty; 
            }

            return msgId;
        }
    }
}
