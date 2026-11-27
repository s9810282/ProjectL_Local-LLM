using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("ProjectL.Tests.Framework")]
[assembly: InternalsVisibleTo("ProjectL.Tests.CoreIntegration")]
[assembly: InternalsVisibleTo("ProjectL.Tests.View")]
[assembly: InternalsVisibleTo("ProjectL.CombatField.Editor.Tests")]
// 공용 로딩 화면(SandstormLoadingUI)이 지금 챕터를 Buffer(CurrentProgress)에서 읽는 데만 쓴다.
[assembly: InternalsVisibleTo("ProjectL.Render.JourneyUI.Integration")]
