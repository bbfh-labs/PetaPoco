using PetaPoco.Internal;
using Shouldly;
using System;
using System.Collections.Generic;
using Xunit;

namespace PetaPoco.Tests.Unit.Core
{
    public class EnumMapperTest
    {
        [Fact]
        public void Mapping_ExistingEnum_Ok()
        {
            var expected = FakeEnum.ExistingValue;
            var enumType = expected.GetType();
            var name = Enum.GetName(enumType, expected);

            var actual = EnumMapper.EnumFromString(enumType, name);

            actual.ShouldBe(expected);
        }

        [Fact]
        public void Mapping_NonExistingEnum_ThrowsMeaningfulException()
        {
            var enumType = typeof(FakeEnum);
            var nonExistentName = "ThisValueDoesNotExistOnAnyEnum";

            try
            {
                EnumMapper.EnumFromString(enumType, nonExistentName);
            }
            catch (KeyNotFoundException ex)
            {
                var message = ex.Message;
                message.ShouldContain(nonExistentName);
                message.ShouldContain(enumType.Name);
                return;
            }

            Assert.False(true, "Expected InvalidOperationException");
        }

        private enum FakeEnum
        {
            ExistingValue
        }
    }
}
