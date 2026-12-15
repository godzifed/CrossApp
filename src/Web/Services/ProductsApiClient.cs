using System.Net;
using System.Net.Http.Json;
using Contracts;
using Web.Contracts;

namespace Web.Services;

public sealed class ProductsApiClient(HttpClient http)
{
    public async Task<PagedResult<ProductDto>> ListAsync(
        string? search = null,
        string sortBy = "sku",
        string sortDir = "asc",
        int page = 1,
        int pageSize = 50,
        CancellationToken ct = default)
    {
        var query = $"api/products?page={page}&pageSize={pageSize}" +
                    $"&sortBy={Uri.EscapeDataString(sortBy)}" +
                    $"&sortDir={Uri.EscapeDataString(sortDir)}";

        if (!string.IsNullOrWhiteSpace(search))
            query += $"&search={Uri.EscapeDataString(search.Trim())}";

        var result = await http.GetFromJsonAsync<PagedResult<ProductDto>>(query, ct);
        return result ?? new PagedResult<ProductDto>([], 0);
    }

    public async Task<ApiResult<ProductDto>> FindAsync(string id, CancellationToken ct = default)
    {
        try
        {
            using var response = await http.GetAsync($"api/products/{Uri.EscapeDataString(id)}", ct);

            if (response.StatusCode == HttpStatusCode.NotFound)
                return new ApiResult<ProductDto>(false, Message: "Запис не знайдено — можливо, його вже видалили.");

            if (!response.IsSuccessStatusCode)
                return new ApiResult<ProductDto>(false, Message: $"Сервер повернув {(int)response.StatusCode}.");

            var item = await response.Content.ReadFromJsonAsync<ProductDto>(ct);
            return item is null
                ? new ApiResult<ProductDto>(false, Message: "Не вдалося прочитати відповідь сервера.")
                : new ApiResult<ProductDto>(true, Value: item);
        }
        catch (HttpRequestException)
        {
            return new ApiResult<ProductDto>(false, Message: "Api недоступний. Перевірте, чи запущено src/Api.");
        }
    }

    public Task<ApiResult> CreateAsync(SaveProductRequest request, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Post, "api/products", request, ct);

    public Task<ApiResult> UpdateAsync(string id, SaveProductRequest request, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Put, $"api/products/{Uri.EscapeDataString(id)}", request, ct);

    public async Task<ApiResult> DeleteAsync(string id, CancellationToken ct = default)
    {
        try
        {
            using var response = await http.DeleteAsync($"api/products/{Uri.EscapeDataString(id)}", ct);

            if (response.IsSuccessStatusCode)
                return new ApiResult(true);

            if (response.StatusCode == HttpStatusCode.NotFound)
                return new ApiResult(false, "Запис уже видалено або не знайдено.");

            return new ApiResult(false, $"Сервер повернув {(int)response.StatusCode}.");
        }
        catch (HttpRequestException)
        {
            return new ApiResult(false, "Api недоступний. Перевірте, чи запущено src/Api.");
        }
    }

    private async Task<ApiResult> SendAsync(
        HttpMethod method,
        string url,
        SaveProductRequest payload,
        CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(method, url)
            {
                Content = JsonContent.Create(payload)
            };
            using var response = await http.SendAsync(request, ct);

            if (response.IsSuccessStatusCode)
                return new ApiResult(true);

            if (response.StatusCode == HttpStatusCode.NotFound)
                return new ApiResult(false, "Запис не знайдено — можливо, його вже видалили.");

            if (response.StatusCode == HttpStatusCode.Conflict)
            {
                var conflict = await TryReadProblemAsync(response, ct);
                return new ApiResult(false, conflict?.Detail ?? conflict?.Title ?? "Конфлікт бізнес-правила.");
            }

            if (response.StatusCode == HttpStatusCode.BadRequest)
            {
                var problem = await TryReadProblemAsync(response, ct);
                return new ApiResult(
                    false,
                    "Дані не пройшли перевірку.",
                    problem?.Errors);
            }

            return new ApiResult(false, $"Сервер повернув {(int)response.StatusCode}.");
        }
        catch (HttpRequestException)
        {
            return new ApiResult(false, "Api недоступний. Перевірте, чи запущено src/Api.");
        }
    }

    private static async Task<ProblemDetailsResponse?> TryReadProblemAsync(
        HttpResponseMessage response,
        CancellationToken ct)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<ProblemDetailsResponse>(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return null;
        }
    }
}