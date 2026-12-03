using System;
using System.Globalization;
using System.Linq;
using System.Text;

namespace AsteTarisio.Core
{
    /// <summary>
    /// The wiki text as a MediaWiki 0.3 import file, laid out like the StradPad bibliography exports
    /// (SP-BiblioBot): the sale page first, then a page for each category the text uses, except "Ref".
    /// </summary>
    public static class WikiXml
    {
        private const string Head =
@"<mediawiki xmlns=""http://www.mediawiki.org/xml/export-0.3/"" xmlns:xsi=""http://www.w3.org/2001/XMLSchema-instance"" xsi:schemaLocation=""http://www.mediawiki.org/xml/export-0.3/ http://www.mediawiki.org/xml/export-0.3.xsd"" version=""0.3"" xml:lang=""en"">
  <siteinfo>
    <sitename>StradPad</sitename>
    <base>http://79.19.116.216:8080/mediawiki/index.php/Main_Page</base>
    <generator>MediaWiki 1.9.3</generator>
    <case>first-letter</case>
      <namespaces>
      <namespace key=""-2"">Media</namespace>
      <namespace key=""-1"">Special</namespace>
      <namespace key=""0"" />
      <namespace key=""1"">Talk</namespace>
      <namespace key=""2"">User</namespace>
      <namespace key=""3"">User talk</namespace>
      <namespace key=""4"">StradPad</namespace>
      <namespace key=""5"">StradPad talk</namespace>
      <namespace key=""6"">Image</namespace>
      <namespace key=""7"">Image talk</namespace>
      <namespace key=""8"">MediaWiki</namespace>
      <namespace key=""9"">MediaWiki talk</namespace>
      <namespace key=""10"">Template</namespace>
      <namespace key=""11"">Template talk</namespace>
      <namespace key=""12"">Help</namespace>
      <namespace key=""13"">Help talk</namespace>
      <namespace key=""14"">Category</namespace>
      <namespace key=""15"">Category talk</namespace>
    </namespaces>
  </siteinfo>
";

        public const string Contributor = "SP-BiblioBot";

        public static string Build(Catalog c, string wikiText, DateTime now)
        {
            string stamp = now.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);
            var sb = new StringBuilder(Head.Replace("\r\n", "\n"));
            int id = 1;

            sb.Append("  <page>\n    <title>").Append(Esc(SaleKey.For(c).WikiPage)).Append("</title> \n    <id>").Append(id).Append("</id> \n");
            sb.Append("    <revision>\n    <id>").Append(id).Append("</id>\n");
            AppendStampAndContributor(sb, stamp);
            sb.Append("  <text xml:space=\"preserve\">\n").Append(Esc(wikiText)).Append("</text>\n</revision>\n</page>\n");

            foreach (string category in SaleKey.Categories(c).Where(x => x != "Ref"))
            {
                id++;
                string name = category.Replace('_', ' ');
                string topic = name.StartsWith("Ref about ", StringComparison.Ordinal) ? name.Substring("Ref about ".Length) : name;
                sb.Append("  <page>\n  <title>Category:").Append(Esc(name)).Append("</title> \n  <id>").Append(id).Append("</id> \n");
                sb.Append("  <revision>\n  <id>").Append(id).Append("</id> \n");
                AppendStampAndContributor(sb, stamp);
                sb.Append("  <comment>Filling article Category:").Append(Esc(name)).Append(" if necessary</comment>\n");
                sb.Append("  <text xml:space=\"preserve\">{{PagenamePF}}\nAvailable Literature on ").Append(Esc(topic)).Append(":\n</text>\n");
                sb.Append("  </revision>\n  </page>\n");
            }
            sb.Append("</mediawiki>\n");
            // The StradPad exports use Windows line ends throughout.
            return sb.ToString().Replace("\r\n", "\n").Replace("\n", "\r\n");
        }

        private static void AppendStampAndContributor(StringBuilder sb, string stamp)
        {
            sb.Append("  <timestamp>").Append(stamp).Append("</timestamp>\n");
            sb.Append("  <contributor>\n  <ip>").Append(Contributor).Append("</ip>\n  </contributor>\n");
        }

        private static string Esc(string s) => (s ?? "").Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
    }
}
