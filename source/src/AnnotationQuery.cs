using System;
using System.Linq;
namespace FileCompass {
 internal static class AnnotationQuery {
  internal static bool Matches(string[] tags,int rating,string comment,string query,bool exact){
   query=query??"";if(exact)return(tags??Array.Empty<string>()).Any(x=>ProjectionFiles.LabelMatches(x,query,true));
   if(query.StartsWith("rating:",StringComparison.OrdinalIgnoreCase)){string value=query.Substring(7).Trim();return value.Length==0?rating>0:Int32.TryParse(value,out int n)&&n>=0&&n<=5&&rating>=n;}
   if(query.StartsWith("comment:",StringComparison.OrdinalIgnoreCase)){string value=query.Substring(8).Trim();return !String.IsNullOrEmpty(comment)&&(value.Length==0||comment.IndexOf(value,StringComparison.CurrentCultureIgnoreCase)>=0);}
   if(query.StartsWith("tag:",StringComparison.OrdinalIgnoreCase))query=query.Substring(4);
   return(tags??Array.Empty<string>()).Any(x=>ProjectionFiles.LabelMatches(x,query,false));
  }
 }
}
