using Newtonsoft.Json;

namespace HlidacStatu.CrvzImport;

/// <summary>
/// One annual report on providing information under Act No. 106/1999 Coll. (§ 18), as published by the Central
/// register of annual reports. The JSON property names are the contract of the existing dataset: they match the JSON
/// schema it was registered with (created by the web CSV import), so they must not be renamed.
/// </summary>
public sealed record AnnualReport
{
    /// <summary>Dataset record id: <see cref="RecordId"/> as text. A new version of a report keeps the record id.</summary>
    [JsonProperty("id")]
    public required string Id { get; init; }

    /// <summary>"ID záznamu": id of the report in the register.</summary>
    [JsonProperty("id_zaznamu")]
    public required long RecordId { get; init; }

    /// <summary>"ID DZ": id of the data message (datová zpráva) the report was delivered in.</summary>
    [JsonProperty("id_dz")]
    public required long DataMessageId { get; init; }

    /// <summary>"Povinný subjekt": the obliged body that publishes the report.</summary>
    [JsonProperty("povinny_subjekt")]
    public required string ObligedBody { get; init; }

    /// <summary>"IČO" of the obliged body, 8 digits with leading zeros; null when the register has none.</summary>
    [JsonProperty("ico")]
    public string? Ico { get; init; }

    /// <summary>"ID DS": data box (datová schránka) of the obliged body.</summary>
    [JsonProperty("id_ds")]
    public required string DataBoxId { get; init; }

    /// <summary>"Výroční zpráva za rok": year the report covers.</summary>
    [JsonProperty("vyrocni_zprava_za_rok")]
    public required int Year { get; init; }

    /// <summary>"Zveřejněno": date the report was published (date only).</summary>
    [JsonProperty("zverejneno")]
    public required DateTime Published { get; init; }

    /// <summary>"URL": page of the report on portal.gov.cz.</summary>
    [JsonProperty("url")]
    public required string Url { get; init; }

    /// <summary>"Verze": version of the report, raised when the body files a correction.</summary>
    [JsonProperty("verze")]
    public required int Version { get; init; }

    /// <summary>"Poslední změna": date of the last change (date only).</summary>
    [JsonProperty("posledni_zmena")]
    public required DateTime LastChange { get; init; }

    [JsonProperty("pocet_podanych_zadosti_o_informace")]
    public required int RequestsFiled { get; init; }

    [JsonProperty("pocet_odmitnutych_zadosti_o_informace")]
    public required int RequestsRefused { get; init; }

    [JsonProperty("pocet_podanych_odvolani_proti_rozhodnuti")]
    public required int AppealsFiled { get; init; }

    /// <summary>"Počet stížností podaných podle § 16a".</summary>
    [JsonProperty("pocet_stiznosti_podanych_podle_16a")]
    public required int ComplaintsFiled { get; init; }

    [JsonProperty("pocet_poskytnutych_vyhradnich_licenci")]
    public required int ExclusiveLicencesGranted { get; init; }

    /// <summary>"Obsahuje opis rozsudku": "true" or "false"; the dataset schema stores the flag as text.</summary>
    [JsonProperty("obsahuje_opis_rozsudku")]
    public required string ContainsJudgmentCopy { get; init; }

    /// <summary>"Obsahuje další informace": "true" or "false"; the dataset schema stores the flag as text.</summary>
    [JsonProperty("obsahuje_dalsi_informace")]
    public required string ContainsOtherInformation { get; init; }
}
