using PostAgent.Shared.Posts.Infrastructure;

namespace PostAgent.Shared.Posts;

public static class PostsServices
{
    public static IServiceCollection AddPosts(this IServiceCollection services) =>
        services
            .AddSingleton<IPostRepository, PostRepository>()
            .AddPostQueues();
}
