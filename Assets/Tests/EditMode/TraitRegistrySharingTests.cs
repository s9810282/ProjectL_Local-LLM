using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Traits.Rules;

namespace ProjectL.Tests.Core
{
    /// <summary>
    /// 특성 등록표는 규칙·정의 팩토리·런타임 상태 팩토리 인스턴스를 모든 전투에 공유한다.
    /// 그 형식이 인스턴스 상태를 갖는 순간 전투끼리 값이 섞이므로, 필드가 생기면 바로 실패한다.
    /// </summary>
    public sealed class TraitRegistrySharingTests
    {
        private static readonly Type[] SharedContracts =
        {
            typeof(ICombatTraitRule),
            typeof(ITraitDefinitionFactory),
            typeof(ITraitRuntimeStateFactory),
        };

        [Test]
        public void EverySharedContractImplementation_HasNoInstanceFields()
        {
            Type[] implementations = new[] { typeof(ICombatTraitRule).Assembly, typeof(TraitRegistry).Assembly }
                .Distinct()
                .SelectMany(assembly => assembly.GetTypes())
                .Where(type => type.IsClass && !type.IsAbstract && SharedContracts.Any(contract => contract.IsAssignableFrom(type)))
                .ToArray();

            Assert.That(implementations, Is.Not.Empty);
            Assert.That(implementations.SelectMany(Offenders).ToArray(), Is.Empty,
                "공유되는 특성 규칙·팩토리는 인스턴스 필드를 가질 수 없습니다. 유닛별 값은 정의에, 변하는 값은 런타임 상태에 두세요.");
        }

        [Test]
        public void DefaultRegistry_SharesOnlyStatelessInstances()
        {
            TraitRegistry registry = TraitRegistry.CreateDefault();

            string[] offenders = registry.OrderedRegistrations
                .SelectMany(registration => new object[]
                {
                    registration.Rule,
                    registration.TraitDefinitionFactory,
                    registration.TraitRuntimeStateFactory,
                })
                .Select(shared => shared.GetType())
                .Distinct()
                .SelectMany(Offenders)
                .ToArray();

            Assert.That(registry.OrderedRegistrations, Is.Not.Empty);
            Assert.That(offenders, Is.Empty);
        }

        private static IEnumerable<string> Offenders(Type type)
        {
            for (Type current = type; current != null && current != typeof(object); current = current.BaseType)
            {
                foreach (FieldInfo field in current.GetFields(
                             BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    yield return $"{type.FullName}.{field.Name}";
            }
        }
    }
}
