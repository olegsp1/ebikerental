using EBikeRental.Application.Abstractions;
using EBikeRental.Application.Bikes;
using EBikeRental.Domain.Entities;

namespace EBikeRental.UnitTests;

public sealed class BikeModelServiceTests
{
    [Fact]
    public async Task CreateAsync_TrimsAndPersistsFolder()
    {
        var repository = new FakeBikeModelRepository();
        var service = new BikeModelService(repository);

        var model = await service.CreateAsync(new BikeModelCommand("  Elvira City  "));

        Assert.Equal("Elvira City", model.Name);
        Assert.Same(model, repository.Added);
        Assert.True(repository.Saved);
    }

    [Fact]
    public async Task UpdateAsync_RenamesExistingFolder()
    {
        var model = new BikeModel { Id = Guid.NewGuid(), Name = "Old" };
        var repository = new FakeBikeModelRepository { Existing = model };
        var service = new BikeModelService(repository);

        var updated = await service.UpdateAsync(model.Id, new BikeModelCommand("  New  "));

        Assert.Same(model, updated);
        Assert.Equal("New", model.Name);
        Assert.True(repository.Saved);
    }

    [Fact]
    public async Task DeleteAsync_RejectsFolderWithBikes()
    {
        var model = new BikeModel { Id = Guid.NewGuid(), Name = "Busy" };
        var repository = new FakeBikeModelRepository
        {
            Existing = model,
            HasBikes = true
        };
        var service = new BikeModelService(repository);

        var result = await service.DeleteAsync(model.Id);

        Assert.Equal(BikeModelDeleteResult.HasBikes, result);
        Assert.Null(repository.Removed);
        Assert.False(repository.Saved);
    }

    [Fact]
    public async Task DeleteAsync_RemovesEmptyFolder()
    {
        var model = new BikeModel { Id = Guid.NewGuid(), Name = "Empty" };
        var repository = new FakeBikeModelRepository { Existing = model };
        var service = new BikeModelService(repository);

        var result = await service.DeleteAsync(model.Id);

        Assert.Equal(BikeModelDeleteResult.Deleted, result);
        Assert.Same(model, repository.Removed);
        Assert.True(repository.Saved);
    }

    private sealed class FakeBikeModelRepository : IBikeModelRepository
    {
        public BikeModel? Existing { get; set; }
        public bool HasBikes { get; set; }
        public BikeModel? Added { get; private set; }
        public BikeModel? Removed { get; private set; }
        public bool Saved { get; private set; }

        public Task<IReadOnlyList<BikeModel>> GetAllAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<BikeModel>>([]);

        public Task<BikeModel?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
            => Task.FromResult<BikeModel?>(null);

        public Task<BikeModel?> GetByIdForUpdateAsync(Guid id, CancellationToken cancellationToken = default)
            => Task.FromResult(Existing is not null && Existing.Id == id ? Existing : null);

        public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default)
            => Task.FromResult(true);

        public Task AddAsync(BikeModel model, CancellationToken cancellationToken = default)
        {
            Added = model;
            return Task.CompletedTask;
        }

        public void Remove(BikeModel model)
        {
            Removed = model;
        }

        public Task<bool> HasBikesAsync(Guid modelId, CancellationToken cancellationToken = default)
            => Task.FromResult(HasBikes);

        public Task SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            Saved = true;
            return Task.CompletedTask;
        }
    }
}
