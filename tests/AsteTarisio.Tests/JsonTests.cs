using System.Collections.Generic;
using AsteTarisio.Core;
using Xunit;

namespace AsteTarisio.Tests
{
    public class JsonTests
    {
        // JSON escape sequences are built at runtime so no editor or shell can collapse them.
        private const string BS = "\\";

        [Fact]
        public void Json_ParsesNestedAndUnicode()
        {
            var root = (Dictionary<string, object>)Json.Parse("{\"a\":[1,2.5,true,null,\"fr" + BS + "u00e8res\"]}");
            var list = (List<object>)root["a"];
            Assert.Equal(new object[] { 1.0, 2.5, true, null, "fr" + (char)0xE8 + "res" }, list.ToArray());
        }

        [Fact]
        public void Json_ParsesSurrogatePairAndEscapes()
        {
            string json = "\"" + BS + "ud834" + BS + "udd1e " + BS + "\"x" + BS + "\"" + BS + "n" + BS + "/\"";
            string expected = new string(new[] { (char)0xD834, (char)0xDD1E }) + " \"x\"\n/";
            Assert.Equal(expected, Json.Parse(json));
        }

        [Fact]
        public void Json_ParseAt_StopsAtEnd()
        {
            var list = (List<object>)Json.ParseAt("xx[1,{\"b\":2}]yy", 2, out int end);
            Assert.Equal(2, list.Count);
            Assert.Equal(13, end);
        }

        [Fact]
        public void JsonExt_ReadsTypedValues()
        {
            var o = Json.Parse("{\"s\":\"x\",\"n\":3,\"d\":2.5,\"b\":true,\"z\":null,\"o\":{\"k\":1},\"l\":[1]}");
            Assert.Equal("x", o.Str("s"));
            Assert.Equal(3, o.Int("n"));
            Assert.Equal(2.5, o.Dbl("d"));
            Assert.True(o.Bool("b"));
            Assert.Null(o.Int("z"));
            Assert.Null(o.Str("missing"));
            Assert.False(o.Bool("missing"));
            Assert.Equal(1, o.Obj("o").Int("k"));
            Assert.Single(o.Arr("l"));
        }
    }
}
