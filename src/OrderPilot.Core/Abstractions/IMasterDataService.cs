using OrderPilot.Core.Models;

namespace OrderPilot.Core.Abstractions;

// Master data: create, read, update and delete customers and stock items in WideWorldImporters.
public interface IMasterDataService
{
    Task<MasterLookups> GetLookupsAsync(CancellationToken ct);
    Task<IReadOnlyList<CityLookup>> SearchCitiesAsync(string name, CancellationToken ct);

    Task<PagedResult<CustomerListRow>> ListCustomersAsync(string? search, int? categoryId, int page, CancellationToken ct);
    Task<CustomerDetails?> GetCustomerAsync(int customerId, CancellationToken ct);
    Task<int> CreateCustomerAsync(CustomerUpsert request, CancellationToken ct);
    Task<bool> UpdateCustomerAsync(int customerId, CustomerUpsert request, CancellationToken ct);
    Task<DeleteCheck?> CheckCustomerDeleteAsync(int customerId, CancellationToken ct);
    Task<bool> DeleteCustomerAsync(int customerId, CancellationToken ct);

    Task<PagedResult<StockItemListRow>> ListStockItemsAsync(string? search, int? supplierId, int page, CancellationToken ct);
    Task<StockItemDetails?> GetStockItemAsync(int stockItemId, CancellationToken ct);
    Task<int> CreateStockItemAsync(StockItemUpsert request, CancellationToken ct);
    Task<bool> UpdateStockItemAsync(int stockItemId, StockItemUpsert request, CancellationToken ct);
    Task<DeleteCheck?> CheckStockItemDeleteAsync(int stockItemId, CancellationToken ct);
    Task<bool> DeleteStockItemAsync(int stockItemId, CancellationToken ct);
}
