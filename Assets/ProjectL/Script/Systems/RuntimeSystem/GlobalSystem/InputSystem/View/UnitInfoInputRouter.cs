using System;
using ProjectL.Framework.Composition;
using ProjectL.Framework.SystemBase;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.InputSystem.Data;

namespace ProjectL.Systems.RuntimeSystem.GlobalSystem.InputSystem.View
{
    public interface IUnitInfoCloseReceiver
    {
        void CloseUnitInfo();
    }

    public interface IUnitInfoCloseRequests : IServiceModule
    {
        void Bind(IUnitInfoCloseReceiver receiver);
        void Unbind(IUnitInfoCloseReceiver receiver);
    }

    /// <summary>보유 유닛 상세의 ESC만 전달합니다. 원래 화면의 입력 세션은 교체하지 않습니다.</summary>
    internal sealed class UnitInfoInputRouter : IUnitInfoCloseRequests, IExportSystemServices
    {
        internal static readonly InputLayer Layer = new("UnitInfo", "UnitInfo");
        private IUnitInfoCloseReceiver _receiver;
        internal IInputController Controller { get; }

        internal UnitInfoInputRouter() => Controller = new CloseController(this);

        public void Bind(IUnitInfoCloseReceiver receiver)
        {
            if (receiver == null) throw new ArgumentNullException(nameof(receiver));
            if (_receiver != null && !ReferenceEquals(_receiver, receiver))
                throw new InvalidOperationException("[UnitInfoInputRouter] 상세 닫기 대상이 이미 연결되어 있습니다.");
            _receiver = receiver;
        }

        public void Unbind(IUnitInfoCloseReceiver receiver)
        {
            if (ReferenceEquals(_receiver, receiver)) _receiver = null;
        }

        public void ExportServices(ISystemWriteSink sink)
        {
            if (sink == null) throw new ArgumentNullException(nameof(sink));
            sink.AddService<IUnitInfoCloseRequests>(this);
        }

        private sealed class CloseController : InputController
        {
            private readonly UnitInfoInputRouter _owner;
            public override string ActionMap => "UnitInfo";
            internal CloseController(UnitInfoInputRouter owner) => _owner = owner;
            protected override void Configure(InputBindings input) => input.Press("Close", Close);
            private void Close() => _owner._receiver?.CloseUnitInfo();
        }
    }
}
