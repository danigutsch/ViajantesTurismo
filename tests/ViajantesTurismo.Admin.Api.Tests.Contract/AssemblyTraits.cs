using TestTraits = ViajantesTurismo.Admin.Api.Tests.Contract.Infrastructure.TestTraits;
using SharedKernel.Testing;


[assembly: TestScope(TestScope.Contract)]
[assembly: Trait(TestTraitNames.AreaName, TestTraits.AdminArea)]
