using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace BotZone.Infrastructure.Services;

/// <summary>
/// What each step of a return wrote, kept together on the case in <c>return_requests.inspection_result</c>.
/// Each step adds its own keys (intake, receipt, inspection, decision, send-back) and replaces nothing an earlier
/// step wrote. Text stored before results were structured is kept as <c>legacyNote</c>.
/// </summary>
public static class ReturnRecord
{
    static readonly JsonSerializerOptions Web=new(JsonSerializerDefaults.Web);

    public static JsonObject Parse(object? stored)
    {
        var text=(stored as string??"").Trim();
        if(text.Length==0)return new JsonObject();
        try{if(text[0]=='{'&&JsonNode.Parse(text) is JsonObject read)return read;}catch(JsonException){}
        return new JsonObject{["legacyNote"]=text};
    }

    /// <summary>The stored record with this step's keys added.</summary>
    public static string Add(object? stored,object step)
    {
        var record=Parse(stored);
        foreach(var (key,value) in JsonSerializer.SerializeToNode(step,Web)!.AsObject())record[key]=value?.DeepClone();
        return record.ToJsonString();
    }

    public static JsonElement Element(object? stored)=>JsonSerializer.SerializeToElement(Parse(stored));

    static string Text(JsonObject? o,string key,string? fallback=null)=>o?[key] is JsonValue v&&v.TryGetValue<string>(out var s)&&s.Length>0?s:fallback??"";
    static bool? Flag(JsonObject o,string key)=>o[key] is JsonValue v&&v.TryGetValue<bool>(out var b)?b:null;
    static string When(object? at)=>at is DateTime d?DateTime.SpecifyKind(d,d.Kind==DateTimeKind.Unspecified?DateTimeKind.Utc:d.Kind).ToUniversalTime().ToString("O",CultureInfo.InvariantCulture):at as string??"";

    /// <summary>
    /// Adds <c>history</c> to each case: who took each step, when, and what they wrote, oldest first. Cases from before
    /// steps were kept on the record are filled from the audit trail each command wrote in its own transaction, and
    /// credited cases name their credit note. The warehouse gets no amounts.
    /// </summary>
    public static async Task Attach(SqlStore sql,List<Dictionary<string,object?>> rows,string role)
    {
        if(rows.Count==0)return;
        var records=rows.ToDictionary(r=>r.S("id"),r=>Parse(r.GetValueOrDefault("inspection_result")));
        var legacy=rows.Where(r=>r.S("state")!="requested"&&!records[r.S("id")].ContainsKey("intakeAt")).Select(r=>r.S("id")).ToArray();
        var trail=legacy.Length==0?[]:await sql.Rows("SELECT action,actor_user_id,occurred_at,reason,after_data,COALESCE(after_data->>'returnId',entity_id) return_id FROM audit_events WHERE (entity_type='command' AND action IN('approve_return_intake','approve_return') AND after_data->>'returnId'=ANY($1)) OR (entity_type='return' AND action IN('receive_return','return_rejected_goods') AND entity_id=ANY($1)) ORDER BY occurred_at,id",(object)legacy);
        var credits=await sql.Rows("SELECT id,credit_note_no,return_request_id,issued_at,reason,total_vnd,approved_by_user_id FROM credit_notes WHERE return_request_id=ANY($1)",rows.Select(r=>r.G("id")).ToArray());
        foreach(var row in rows)
        {
            var id=row.S("id");var rec=records[id];var steps=new List<Dictionary<string,object?>>();
            Dictionary<string,object?>? Last(string action)=>trail.LastOrDefault(t=>t.S("action")==action&&t.S("return_id")==id);
            void Add(string step,string by,string at,string note,params (string Key,object? Value)[] extra)
            {
                var entry=new Dictionary<string,object?>{["step"]=step,["by"]=by,["at"]=at,["note"]=note};
                foreach(var (key,value) in extra)if(value is not null)entry[key]=value;
                steps.Add(entry);
            }
            var intake=Last("approve_return_intake");var intakeNote=Text(rec,"intakeNote");
            if(intakeNote.Length>0||intake is not null)
                Add("intake",Text(rec,"intakeBy",intake?.S("actor_user_id")),Text(rec,"intakeAt",When(intake?["occurred_at"])),intakeNote.Length>0?intakeNote:intake!.S("reason"),
                    ("approved",Flag(rec,"approved")??(intake is null?(bool?)null:intake.J("after_data").Text("state","")=="approved")));
            var receipt=Last("receive_return");var receivedNote=Text(rec,"receivedNote");
            if(receivedNote.Length>0||receipt is not null)
                Add("receive",Text(rec,"receivedBy",receipt?.S("actor_user_id")),Text(rec,"receivedAt",When(receipt?["occurred_at"])),receivedNote.Length>0?receivedNote:receipt!.S("reason"));
            if(Text(rec,"condition").Length>0||row.GetValueOrDefault("inspected_at") is not null)
                Add("inspect",row.S("inspected_by"),When(row.GetValueOrDefault("inspected_at")),Text(rec,"note",Text(rec,"legacyNote")),("condition",Text(rec,"condition") is {Length:>0} c?c:null),("eligible",Flag(rec,"eligible")));
            else if(Text(rec,"legacyNote") is {Length:>0} old)Add("note","","",old);
            var credit=credits.FirstOrDefault(c=>c.S("return_request_id")==id);var decided=Last("approve_return");
            if(credit is not null)
                Add("decision",Text(rec,"decidedBy",credit.S("approved_by_user_id")),Text(rec,"decidedAt",When(credit.GetValueOrDefault("issued_at"))),Text(rec,"decisionNote",credit.S("reason")),
                    ("decision","credited"),("restock",Flag(rec,"restock")),("creditNoteId",credit.S("id")),("creditNoteNo",credit.S("credit_note_no")),("totalVnd",role=="warehouse_staff"?null:credit.S("total_vnd")));
            else if(Text(rec,"decisionNote").Length>0||decided is not null)
                Add("decision",Text(rec,"decidedBy",decided?.S("actor_user_id")),Text(rec,"decidedAt",When(decided?["occurred_at"])),Text(rec,"decisionNote",decided?.S("reason")),
                    ("decision",Text(rec,"decision",decided?.J("after_data").Text("state",""))));
            var sent=Last("return_rejected_goods");
            if(rec["sendBack"] is JsonObject back)Add("sendback",Text(back,"by"),Text(back,"at"),Text(back,"note"),("trackingNo",Text(back,"trackingNo")));
            else if(sent is not null)Add("sendback",sent.S("actor_user_id"),When(sent["occurred_at"]),sent.S("reason"),("trackingNo",sent.J("after_data").Text("trackingNo","")));
            // The owner confirmed there was nothing to refund, which closed the case (D14).
            if(rec["noRefund"] is JsonObject none)Add("norefund",Text(none,"by"),Text(none,"at"),"",("creditNoteId",Text(none,"creditNoteId") is {Length:>0} cn?cn:null));
            row["history"]=steps;
        }
    }

    /// <summary>The tracking number of an earlier send-back of this case, on the record or, for older cases, in the audit trail.</summary>
    public static async Task<string?> SentBack(SqlStore sql,Dictionary<string,object?> r)
    {
        if(Parse(r.GetValueOrDefault("inspection_result"))["sendBack"] is JsonObject back)return Text(back,"trackingNo");
        var logged=await sql.Optional("SELECT COALESCE(after_data->>'trackingNo','') tracking FROM audit_events WHERE entity_type='return' AND action='return_rejected_goods' AND entity_id=$1 ORDER BY occurred_at DESC LIMIT 1",r.S("id"));
        return logged?.S("tracking");
    }
}
