// ============================================================================
// RiftRunner — Core / StateMachine / GameStateMachine.cs
// Minimal, explicit flow control. Publishes GameStateChangedEvent on every move
// so any module (UI, audio, world) can react without coupling to the machine.
// ============================================================================
namespace RiftRunner.Core
{
    public sealed class GameStateMachine : IGameStateMachine
    {
        private readonly IEventBus _bus;
        public GameStateId Current { get; private set; } = GameStateId.Boot;

        public GameStateMachine(IEventBus bus) { _bus = bus; }

        public void Set(GameStateId id)
        {
            if (id == Current) return;
            var prev = Current;
            Current = id;
            _bus.Publish(new GameStateChangedEvent(prev, id));
        }
    }
}
