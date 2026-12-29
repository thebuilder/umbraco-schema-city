using System.Reflection;
using SchemaCity.Graph;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Sync;

namespace SchemaCity.Tests;

public class SchemaGraphCacheTests
{
    [Fact]
    public void A_change_that_lands_while_the_graph_is_built_is_in_the_next_one()
    {
        List<EntityContainer> folders = [];
        SchemaGraphBuilder? builder = null;
        int reads = 0;
        builder = Builder(() =>
        {
            EntityContainer[] read = [.. folders];
            if (++reads == 1)
            {
                // Umbraco announces a new folder right after this build has read the folders.
                folders.Add(new EntityContainer(Umbraco.Cms.Core.Constants.ObjectTypes.DocumentType) { Id = 1, Name = "Pages" });
                builder!.Handle(new ContentTypeCacheRefresherNotification(new object(), MessageType.RefreshAll));
            }

            return read;
        });

        Assert.Empty(builder.Build().Folders);

        Assert.Equal("Pages", Assert.Single(builder.Build().Folders).Name);
        builder.Build();
        Assert.Equal(2, reads);
    }

    private static SchemaGraphBuilder Builder(Func<IEnumerable<EntityContainer>> folders) => new(
        Service<IContentTypeService>.With(folders),
        Service<IDataTypeService>.With(folders),
        Service<IDataTypeContainerService>.With(folders),
        Service<IMediaTypeService>.With(folders),
        Service<IMemberTypeService>.With(folders));

    /// <summary>A service without types, whose Document Type folders come from the test.</summary>
    public class Service<T> : DispatchProxy
        where T : class
    {
        private Func<IEnumerable<EntityContainer>> _folders = null!;

        public static T With(Func<IEnumerable<EntityContainer>> folders)
        {
            T proxy = Create<T, Service<T>>();
            ((Service<T>)(object)proxy)._folders = folders;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => targetMethod switch
        {
            { Name: "GetContainers" } => _folders(),
            { ReturnType: var type } when type == typeof(Task<IEnumerable<IDataType>>) => Task.FromResult<IEnumerable<IDataType>>([]),
            { ReturnType: var type } when type == typeof(Task<IEnumerable<EntityContainer>>) => Task.FromResult<IEnumerable<EntityContainer>>([]),
            { ReturnType: var type } when type == typeof(IEnumerable<IContentType>) => Array.Empty<IContentType>(),
            { ReturnType: var type } when type == typeof(IEnumerable<IMediaType>) => Array.Empty<IMediaType>(),
            { ReturnType: var type } when type == typeof(IEnumerable<IMemberType>) => Array.Empty<IMemberType>(),
            _ => throw new NotSupportedException(targetMethod?.Name),
        };
    }
}
