using System.Net;
using SharedKernel.BuildingBlocks;
using SharedKernel.HttpClients;
using SharedKernel.InputNormalization;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Testing.Fakes.ApiClients;

public sealed class FakeToursApiClient : IToursApiClient
{
    private readonly List<GetTourDto> _tours = [];
    private readonly List<(int Page, TourPageSort Sort, bool Descending)> _tourPageRequests = [];
    private readonly List<CreateTourDto> _createTourRequests = [];
    private Exception? _createTourException;
    private HttpOutcome? _createTourOutcome;
    private Exception? _getTourByIdException;
    private Func<Guid, CancellationToken, Task<HttpOutcome<GetTourDto>>>? _getTourByIdHandler;
    private HttpOutcome<GetTourDto>? _getTourByIdOutcome;
    private HttpOutcome<GetTourPageDto>? _getTourPageOutcome;
    private Func<TourOptionSearchDto, CancellationToken, Task<HttpOutcome<GetTourOptionsDto>>>? _searchTourOptionsHandler;
    private Exception? _updateTourException;
    private HttpOutcome? _updateTourOutcome;

    /// <summary>Gets every create request, refused ones included, in call order.</summary>
    public IReadOnlyList<CreateTourDto> CreateTourRequests => _createTourRequests.AsReadOnly();

    /// <summary>Gets the page requests made by the overview grid.</summary>
    public IReadOnlyList<(int Page, TourPageSort Sort, bool Descending)> TourPageRequests => _tourPageRequests.AsReadOnly();

    /// <inheritdoc />
    public Task<HttpOutcome<GetTourPageDto>> GetTourPage(int page, TourPageSort sort, bool descending, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        _tourPageRequests.Add((page, sort, descending));
        if (_getTourPageOutcome is not null)
        {
            return Task.FromResult(_getTourPageOutcome);
        }

        var window = PageWindow.Create(page, ContractConstants.TourListPageSize, _tours.Count);
        var ordered = sort switch
        {
            TourPageSort.Identifier => OrderTours(tour => tour.Identifier, descending),
            TourPageSort.Name => OrderTours(tour => tour.Name, descending),
            TourPageSort.StartDate => OrderTours(tour => tour.StartDate, descending),
            TourPageSort.EndDate => OrderTours(tour => tour.EndDate, descending),
            TourPageSort.Price => OrderTours(tour => tour.Price, descending),
            TourPageSort.CurrentCustomerCount => OrderTours(tour => tour.CurrentCustomerCount, descending),
            _ => _tours.OrderByDescending(tour => tour.Id)
        };
        var rows = ordered.ThenByDescending(tour => tour.Id)
            .Skip(window.Skip).Take(window.Take).Select(DtoBuilders.ToTourListItem).ToArray();
        return Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, new GetTourPageDto(rows, window.Total)));
    }

    private IOrderedEnumerable<GetTourDto> OrderTours<TKey>(Func<GetTourDto, TKey> key, bool descending) =>
        descending ? _tours.OrderByDescending(key) : _tours.OrderBy(key);

    /// <summary>Configures an explicit response for requests from the overview grid.</summary>
    /// <param name="outcome">The response to return.</param>
    public void SetGetTourPageOutcome(HttpOutcome<GetTourPageDto> outcome) => _getTourPageOutcome = outcome;

    public async Task<HttpOutcome<GetTourOptionsDto>> SearchTourOptions(TourOptionSearchDto request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        ct.ThrowIfCancellationRequested();
        if (_searchTourOptionsHandler is not null)
        {
            return await _searchTourOptionsHandler(request, ct);
        }

        var key = SearchKey.Of(request.Query);
        var matches = _tours.Where(tour => SearchKey.Of(tour.Name).Contains(key, StringComparison.Ordinal) ||
            SearchKey.Of(tour.Identifier).Contains(key, StringComparison.Ordinal)).ToArray();
        var choices = matches.OrderByDescending(tour => tour.Id)
            .Take(Math.Clamp(request.Limit, 1, ContractConstants.MaxTourOptions))
            .Select(tour => new GetTourOptionDto(tour.Id, tour.Name, tour.Identifier, tour.StartDate))
            .ToArray();
        return HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, new GetTourOptionsDto(choices, matches.Length));
    }

    public void SetSearchTourOptionsHandler(Func<TourOptionSearchDto, CancellationToken, Task<HttpOutcome<GetTourOptionsDto>>> handler) =>
        _searchTourOptionsHandler = handler ?? throw new ArgumentNullException(nameof(handler));

    public async Task<HttpOutcome<GetTourDto>> GetTourById(Guid id, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        if (_getTourByIdHandler is not null)
        {
            return await _getTourByIdHandler(id, ct);
        }

        if (_getTourByIdException is not null)
        {
            throw _getTourByIdException;
        }

        if (_getTourByIdOutcome is not null)
        {
            return _getTourByIdOutcome;
        }

        var tour = _tours.FirstOrDefault(t => t.Id == id);
        return tour is null
            ? HttpOutcomeMapper.Status<GetTourDto>(HttpOutcomeKind.NotFound, HttpStatusCode.NotFound)
            : HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, tour) with
            {
                ETag = "\"1\""
            };
    }

    public Task<HttpOutcome> CreateTour(CreateTourDto dto, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(dto);
        ct.ThrowIfCancellationRequested();
        _createTourRequests.Add(dto);

        if (_createTourException is not null)
        {
            throw _createTourException;
        }

        if (_createTourOutcome is not null)
        {
            return Task.FromResult(_createTourOutcome);
        }

        var newTour = DtoBuilders.WithCapacityFacts(new GetTourDto
        {
            Id = dto.Id,
            Identifier = dto.Identifier,
            Name = dto.Name,
            StartDate = dto.StartDate,
            EndDate = dto.EndDate,
            Price = dto.Price,
            SingleRoomSupplementPrice = dto.SingleRoomSupplementPrice,
            RegularBikePrice = dto.RegularBikePrice,
            EBikePrice = dto.EBikePrice,
            Currency = dto.Currency,
            IncludedServices = dto.IncludedServices,
            MinCustomers = dto.MinCustomers,
            MaxCustomers = dto.MaxCustomers,
            CurrentCustomerCount = 0
        });

        _tours.Add(newTour);

        return Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.Created, new Uri($"/api/v1/tours/{newTour.Id}", UriKind.Relative)));
    }

    public Task<HttpOutcome> UpdateTour(Guid id, UpdateTourDto dto, string entityTag, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(dto);
        ct.ThrowIfCancellationRequested();

        if (_updateTourException is not null)
        {
            throw _updateTourException;
        }

        if (_updateTourOutcome is not null)
        {
            return Task.FromResult(_updateTourOutcome);
        }

        var tour = _tours.FirstOrDefault(t => t.Id == id);
        if (tour is null)
        {
            return Task.FromResult(HttpOutcomeMapper.Status(HttpOutcomeKind.NotFound, HttpStatusCode.NotFound));
        }

        var index = _tours.IndexOf(tour);
        _tours[index] = DtoBuilders.WithCapacityFacts(tour with
        {
            Identifier = dto.Identifier,
            Name = dto.Name,
            StartDate = dto.StartDate,
            EndDate = dto.EndDate,
            Price = dto.Price,
            SingleRoomSupplementPrice = dto.SingleRoomSupplementPrice,
            RegularBikePrice = dto.RegularBikePrice,
            EBikePrice = dto.EBikePrice,
            Currency = dto.Currency,
            IncludedServices = dto.IncludedServices,
            MinCustomers = dto.MinCustomers,
            MaxCustomers = dto.MaxCustomers
        });

        return Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.NoContent, location: null));
    }

    /// <summary>Gets or sets the currency the settings name for new tours.</summary>
    public string DefaultCurrency { get; set; } = Currency.Eur.Code;

    /// <summary>Gets or sets a response that replaces the stored settings, or <see langword="null" /> to answer with them.</summary>
    public HttpOutcome<GetTourSettingsDto>? GetTourSettingsOutcome
    {
        get; set;
    }

    /// <summary>Gets or sets a response that refuses a settings change, or <see langword="null" /> to store it.</summary>
    public HttpOutcome? UpdateTourSettingsOutcome
    {
        get; set;
    }

    /// <inheritdoc />
    public Task<HttpOutcome<GetTourSettingsDto>> GetTourSettings(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(GetTourSettingsOutcome
            ?? HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, new GetTourSettingsDto { DefaultCurrency = DefaultCurrency }));
    }

    /// <inheritdoc />
    public Task<HttpOutcome> UpdateTourSettings(UpdateTourSettingsDto settings, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ct.ThrowIfCancellationRequested();
        if (UpdateTourSettingsOutcome is not null)
        {
            return Task.FromResult(UpdateTourSettingsOutcome);
        }

        DefaultCurrency = settings.DefaultCurrency;
        return Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.NoContent, location: null));
    }

    public void AddTour(GetTourDto tour) => _tours.Add(tour);

    public void AddTours(IEnumerable<GetTourDto> tours) => _tours.AddRange(tours);

    public void SetGetTourByIdHandler(Func<Guid, CancellationToken, Task<HttpOutcome<GetTourDto>>> handler) =>
        _getTourByIdHandler = handler ?? throw new ArgumentNullException(nameof(handler));

    public void SetGetTourByIdException(Exception exception) => _getTourByIdException = exception;

    public void SetGetTourByIdOutcome(HttpOutcome<GetTourDto> outcome) => _getTourByIdOutcome = outcome;

    public void SetCreateTourException(Exception exception) => _createTourException = exception;

    public void SetCreateTourOutcome(HttpOutcome outcome) => _createTourOutcome = outcome;

    public void SetUpdateTourException(Exception exception) => _updateTourException = exception;

    public void SetUpdateTourOutcome(HttpOutcome outcome) => _updateTourOutcome = outcome;
}
