using EShop.Messaging.Consumers;
using EShop.Messaging.Outbox;
using EShop.Messaging.RabbitMq;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EShop.Messaging;

public static class MessagingExtensions
{
    public static IServiceCollection AddEShopMessaging(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        services.Configure<RabbitMqOptions>(configuration.GetSection(RabbitMqOptions.SectionName));
        // One connection per process; channels are opened from it by each publisher and consumer.
        services.AddSingleton<RabbitMqConnection>();
        return services;
    }

    // For producers: publishes the events written to the outbox of TContext. One publisher per database (#85): it
    // publishes every pending row, whichever service wrote it, and a second one would break their order.
    public static IServiceCollection AddOutboxPublisher<TContext>(this IServiceCollection services)
        where TContext : DbContext => services.AddHostedService<OutboxPublisher<TContext>>();

    // For consumers: a background service that delivers the messages of this queue to THandler,
    // with the inbox in TContext.
    public static IServiceCollection AddMessageConsumer<THandler, TContext>(
        this IServiceCollection services,
        ConsumerQueue queue
    )
        where THandler : class, IMessageHandler
        where TContext : DbContext =>
        services
            .AddScoped<THandler>()
            .AddSingleton(new ConsumerRegistration<THandler>(queue))
            .AddHostedService<MessageConsumer<THandler, TContext>>();
}
