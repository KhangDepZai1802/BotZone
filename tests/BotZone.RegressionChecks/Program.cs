using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using BotZone.Admin.WinForms;
using BotZone.Contracts;
using BotZone.Infrastructure.Services;

var output=Path.GetFullPath("artifacts/regression-checks");Directory.CreateDirectory(output);
var results=new List<object>();
void Check(string name,Action action){action();results.Add(new{name,passed=true});Console.WriteLine("PASS "+name);}
void Equal<T>(T expected,T actual){if(!EqualityComparer<T>.Default.Equals(expected,actual))throw new Exception($"Expected {expected}, got {actual}.");}
Check("Native unlimited promotion quotas accept JSON null and omitted fields",()=>{
 var input=JsonSerializer.SerializeToElement(new{maxUses=(int?)null,maxUsesPerCustomer=(int?)null,quantity=10});
 Equal(0,input.Int("maxUses"));Equal(0,input.Int("maxUsesPerCustomer"));Equal(5,input.Int("missing",5));Equal(10,input.Int("quantity"));
});
Check("Invalid optional integers produce validation errors instead of HTTP 500",()=>{
 foreach(var raw in new[]{"{\"maxUses\":\"wrong\"}","{\"maxUses\":1.5}","{\"maxUses\":2147483648}","{\"maxUses\":true}"}){
  try{JsonDocument.Parse(raw).RootElement.Int("maxUses");throw new Exception("Invalid integer accepted.");}
  catch(BusinessException ex){Equal("VALIDATION_ERROR",ex.Code);Equal(400,ex.Status);}
 }
});
var xlsx=Path.Combine(output,"Hóa đơn có dấu và khoảng trắng.xlsx");File.WriteAllText(xlsx,"launcher fixture");
Check("Removed WPS association falls back to Excel with a single literal filename argument",()=>{
 var attempts=new List<ProcessStartInfo>();
 var app=DocumentLauncher.Open(xlsx,name=>name=="excel.exe"?@"C:\Program Files\Microsoft Office\EXCEL.EXE":null,info=>{
  attempts.Add(info);if(info.UseShellExecute)throw new Win32Exception(2);
 });
 Equal(2,attempts.Count);Equal("Microsoft Excel",app);Equal(false,attempts[1].UseShellExecute);Equal(1,attempts[1].ArgumentList.Count);Equal(xlsx,attempts[1].ArgumentList[0]);
});
Check("Working associations are preserved",()=>{
 var attempts=0;DocumentLauncher.Open(xlsx,_=>throw new Exception("Fallback should not be used."),info=>{Equal(true,info.UseShellExecute);attempts++;});Equal(1,attempts);
});
Check("Launch failure retains a clear saved-file recovery message",()=>{
 try{DocumentLauncher.Open(xlsx,_=>null,_=>throw new Win32Exception(5));throw new Exception("Launch error ignored.");}
 catch(InvalidOperationException ex){Equal(true,ex.Message.Contains("Tệp đã lưu thành công"));}
});
Check("Missing files fail before starting an application",()=>{
 try{DocumentLauncher.Open(Path.Combine(output,"missing.xlsx"),_=>null,_=>throw new Exception("Should not start."));throw new Exception("Missing file accepted.");}
 catch(FileNotFoundException){}
});
if(args.Contains("--open-real-exports")){
 foreach(var extension in new[]{"pdf","xlsx"}){
  var filename=Path.GetFullPath($"artifacts/winforms/db-requirements-review-20261118/invoices.{extension}");
  var application=DocumentLauncher.Open(filename);results.Add(new{name="Open real "+extension,passed=true,application});Console.WriteLine($"OPEN {extension}: {application}");
 }
}
await File.WriteAllTextAsync(Path.Combine(output,"result.json"),JsonSerializer.Serialize(new{at=DateTimeOffset.UtcNow,results},new JsonSerializerOptions{WriteIndented=true}));
