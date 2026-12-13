namespace Aioros.Generators.Tests.Pages;

/// <summary>The parts of System.Reactive, Prism, MediatR, MvvmLight and the legacy Microsoft.Toolkit.Mvvm that publish to code registered elsewhere, compiled as the libraries an app references.</summary>
internal static class DispatcherStubs
{
    public const string Reactive = """
        namespace System.Reactive.Subjects
        {
            public interface ISubject<TSource, TResult> : System.IObserver<TSource>, System.IObservable<TResult> { }

            public interface ISubject<T> : ISubject<T, T> { }

            public class SubjectBase<T> : ISubject<T>
            {
                public virtual void OnNext(T value) { }
                public virtual void OnError(System.Exception error) { }
                public virtual void OnCompleted() { }
                public virtual System.IDisposable Subscribe(System.IObserver<T> observer) => null!;
            }

            public sealed class Subject<T> : SubjectBase<T>
            {
                public override void OnNext(T value) { }
            }

            public sealed class BehaviorSubject<T>(T value) : SubjectBase<T>
            {
                public T Value { get; } = value;
                public override void OnNext(T value) { }
            }

            public sealed class ReplaySubject<T> : SubjectBase<T> { }

            public sealed class AsyncSubject<T> : SubjectBase<T>
            {
                public override void OnCompleted() { }
            }
        }
        """;

    public const string Prism = """
        namespace Prism.Events
        {
            public abstract class EventBase { }

            public sealed class SubscriptionToken { }

            public class PubSubEvent<TPayload> : EventBase
            {
                public virtual void Publish(TPayload payload) { }
                public virtual SubscriptionToken Subscribe(System.Action<TPayload> action) => new();
            }

            public interface IEventAggregator
            {
                TEventType GetEvent<TEventType>() where TEventType : EventBase, new();
            }
        }
        """;

    public const string MediatR = """
        namespace MediatR
        {
            public interface IRequest<out TResponse> { }

            public interface INotification { }

            public interface ISender
            {
                System.Threading.Tasks.Task<TResponse> Send<TResponse>(IRequest<TResponse> request, System.Threading.CancellationToken cancellationToken = default);
            }

            public interface IPublisher
            {
                System.Threading.Tasks.Task Publish<TNotification>(TNotification notification, System.Threading.CancellationToken cancellationToken = default) where TNotification : INotification;
            }

            public interface IMediator : ISender, IPublisher { }

            public class Mediator : IMediator
            {
                public System.Threading.Tasks.Task<TResponse> Send<TResponse>(IRequest<TResponse> request, System.Threading.CancellationToken cancellationToken = default) => null!;
                public System.Threading.Tasks.Task Publish<TNotification>(TNotification notification, System.Threading.CancellationToken cancellationToken = default) where TNotification : INotification => System.Threading.Tasks.Task.CompletedTask;
            }
        }
        """;

    public const string MvvmLight = """
        namespace GalaSoft.MvvmLight.Messaging
        {
            public interface IMessenger
            {
                void Send<TMessage>(TMessage message);
                void Register<TMessage>(object recipient, System.Action<TMessage> action);
            }

            public class Messenger : IMessenger
            {
                public static IMessenger Default { get; } = new Messenger();
                public virtual void Send<TMessage>(TMessage message) { }
                public virtual void Register<TMessage>(object recipient, System.Action<TMessage> action) { }
            }
        }

        namespace GalaSoft.MvvmLight
        {
            public abstract class ViewModelBase
            {
                protected virtual void Broadcast<T>(T oldValue, T newValue, string propertyName) { }
            }
        }
        """;

    public const string LegacyToolkit = """
        namespace Microsoft.Toolkit.Mvvm.Messaging
        {
            public interface IMessenger
            {
                TMessage Send<TMessage, TToken>(TMessage message, TToken token) where TMessage : class where TToken : System.IEquatable<TToken>;
            }

            public sealed class WeakReferenceMessenger : IMessenger
            {
                public static WeakReferenceMessenger Default { get; } = new();
                public TMessage Send<TMessage, TToken>(TMessage message, TToken token) where TMessage : class where TToken : System.IEquatable<TToken> => message;
            }
        }
        """;
}
