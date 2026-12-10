namespace BotZone.Infrastructure.Services;

/// <summary>
/// What the admin reads about each product model (D17): one row per model, with its Vietnamese and English content as
/// stored (name, description, search title, draft or published), its sale versions (SKU, options, price, units for
/// sale) and, for an accessory, the models it fits. The catalogue read stays one row per SKU with the Vietnamese name
/// only; this one lists models that have no version yet too. Read-only, for the same four staff roles as the catalogue.
/// The content editor opens on what is saved and sends it back as <c>expected</c>, so <c>update_translation</c> can
/// refuse to overwrite a save made in another session (<see cref="Expected"/>).
/// </summary>
public static class ProductContent
{
    static string Locale(string code)=>$"(SELECT jsonb_build_object('name',t.name,'description',t.description,'seoTitle',t.seo_title,'status',t.content_status) FROM product_translations t WHERE t.product_id=p.id AND t.locale='{code}')";

    /// <summary>One row per product model.</summary>
    public static readonly string Query=$"""
        SELECT p.id,p.slug,p.model_code,p.business_status,p.generation,c.code category_code,c.name_vi category,c.active category_active,
          COALESCE((SELECT t.name FROM product_translations t WHERE t.product_id=p.id AND t.locale='vi'),'') name,
          {Locale("vi")} vi,{Locale("en")} en,
          COALESCE((SELECT jsonb_agg(jsonb_build_object('id',v.id,'sku',v.sku,'options',v.options,'priceVnd',v.price_vnd::text,'careFeeVnd',v.care_fee_vnd::text,
              'standardWarrantyMonths',v.standard_warranty_months,'trackingMode',v.tracking_mode,'active',v.active,'available',COALESCE(s.available,0)) ORDER BY v.sku)
            FROM product_variants v LEFT JOIN variant_stock s ON s.variant_id=v.id WHERE v.product_id=p.id),'[]'::jsonb) variants,
          COALESCE((SELECT jsonb_agg(pc.target_product_id ORDER BY pc.target_product_id) FROM product_compatibilities pc WHERE pc.accessory_product_id=p.id),'[]'::jsonb) compatible
        FROM products p JOIN categories c ON c.id=p.category_id
        """;

    /// <summary>
    /// Saves one locale only if it still holds what the editor opened (<paramref name="was"/>): the comparison is part of
    /// the UPDATE itself. A locale with nothing saved yet is created when the editor opened it empty. Returns null when
    /// another save came first; nothing is written then.
    /// </summary>
    public static async Task<Dictionary<string,object?>?> Expected(SqlStore sql,Guid product,string locale,string name,string description,string seo,string status,System.Text.Json.JsonElement was)
    {
        string oldName=was.Text("name",""),oldDescription=was.Text("description",""),oldSeo=was.Text("seoTitle",""),oldStatus=was.Text("contentStatus","");
        var updated=await sql.Optional("UPDATE product_translations SET name=$3,description=$4,seo_title=$5,content_status=$6 WHERE product_id=$1 AND locale=$2 AND name=$7 AND description=$8 AND seo_title=$9 AND content_status=$10 RETURNING product_id,locale,content_status",
            product,locale,name,description,seo,status,oldName,oldDescription,oldSeo,oldStatus);
        if(updated is not null||oldName.Length+oldDescription.Length+oldSeo.Length+oldStatus.Length>0)return updated;
        return await sql.Optional("INSERT INTO product_translations(product_id,locale,name,description,seo_title,content_status) VALUES($1,$2,$3,$4,$5,$6) ON CONFLICT(product_id,locale) DO NOTHING RETURNING product_id,locale,content_status",
            product,locale,name,description,seo,status);
    }
}
