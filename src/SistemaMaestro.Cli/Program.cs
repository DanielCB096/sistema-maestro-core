using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using SistemaMaestro.Core.Health;
using SistemaMaestro.Core.Licensing;
using SistemaMaestro.Core.Updates;

return Run(args);

static int Run(string[] args)
{
    if (args.Length == 0 || args[0] is "-h" or "--help" or "ayuda")
    {
        Help();
        return args.Length == 0 ? 1 : 0;
    }

    try
    {
        return args[0].ToLowerInvariant() switch
        {
            "keygen" or "generar-claves" => Keygen(args),
            "issue" or "emitir" => Issue(args),
            "verify" or "verificar" => Verify(args),
            "manifest" or "manifiesto" => Manifest(args),
            "health" or "salud" => Health(args),
            _ => Error($"Comando desconocido: {args[0]}"),
        };
    }
    catch (Exception exception)
    {
        return Error(exception.Message);
    }
}

static int Keygen(string[] args)
{
    var privatePath = Option(args, "--private") ?? Option(args, "--privada")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".sistema-maestro", "private.pem");
    var publicPath = Option(args, "--public") ?? Option(args, "--publica");

    using var rsa = RSA.Create(3072);
    var privatePem = rsa.ExportRSAPrivateKeyPem();
    var publicPem = rsa.ExportSubjectPublicKeyInfoPem();

    var directory = Path.GetDirectoryName(Path.GetFullPath(privatePath));
    if (!string.IsNullOrWhiteSpace(directory)) Directory.CreateDirectory(directory);
    File.WriteAllText(privatePath, privatePem);

    Console.WriteLine($"Llave privada: {Path.GetFullPath(privatePath)}");
    Console.WriteLine("Guárdala fuera del repositorio y no la compartas.");
    Console.WriteLine();
    Console.WriteLine("Llave pública:");
    Console.WriteLine(publicPem);

    if (!string.IsNullOrWhiteSpace(publicPath))
    {
        File.WriteAllText(publicPath, publicPem);
        Console.WriteLine($"Llave pública escrita en {Path.GetFullPath(publicPath)}");
    }

    return 0;
}

static int Issue(string[] args)
{
    var privatePath = Option(args, "--private") ?? Option(args, "--privada")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".sistema-maestro", "private.pem");
    var product = Option(args, "--product") ?? Option(args, "--producto");
    var customer = Option(args, "--customer") ?? Option(args, "--cliente");
    var licenseId = Option(args, "--license-id") ?? Option(args, "--folio");
    var seats = int.TryParse(Option(args, "--seats") ?? Option(args, "--puestos"), out var parsedSeats)
        ? parsedSeats
        : 1;
    var supportText = Option(args, "--support-until") ?? Option(args, "--soporte-hasta");
    var features = (Option(args, "--features") ?? Option(args, "--caracteristicas") ?? string.Empty)
        .Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .ToList();
    var notes = Option(args, "--notes") ?? Option(args, "--notas") ?? string.Empty;
    var output = Option(args, "--out") ?? Option(args, "--salida")
        ?? $"licencia-{licenseId ?? "nueva"}.sml";

    if (string.IsNullOrWhiteSpace(product)) return Error("Falta --product");
    if (string.IsNullOrWhiteSpace(customer)) return Error("Falta --customer");
    if (string.IsNullOrWhiteSpace(licenseId)) return Error("Falta --license-id");
    if (!File.Exists(privatePath)) return Error($"No existe la llave privada: {privatePath}");

    DateOnly? supportUntil = null;
    if (!string.IsNullOrWhiteSpace(supportText))
    {
        if (!DateOnly.TryParseExact(supportText, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var date))
        {
            return Error("--support-until debe ser yyyy-MM-dd");
        }
        supportUntil = date;
    }

    var license = new LicensePayload
    {
        Product = product,
        Customer = customer,
        LicenseId = licenseId,
        Issued = DateOnly.FromDateTime(DateTime.Today),
        Seats = seats,
        SupportUntil = supportUntil,
        Features = features,
        Notes = notes,
    };

    var content = LicenseCodec.Create(license, File.ReadAllText(privatePath));
    var outputDirectory = Path.GetDirectoryName(Path.GetFullPath(output));
    if (!string.IsNullOrWhiteSpace(outputDirectory)) Directory.CreateDirectory(outputDirectory);
    File.WriteAllText(output, content);

    Console.WriteLine($"Licencia emitida: {Path.GetFullPath(output)}");
    Console.WriteLine($"Producto: {license.Product}");
    Console.WriteLine($"Cliente: {license.Customer}");
    Console.WriteLine($"Folio: {license.LicenseId}");
    Console.WriteLine($"Puestos: {license.Seats}");
    Console.WriteLine($"Soporte hasta: {(supportUntil?.ToString("yyyy-MM-dd") ?? "sin fecha")}");
    return 0;
}

static int Health(string[] args)
{
    if (args.Length < 2 || args[1] is "-h" or "--help")
    {
        Console.WriteLine("""
            health show --file health.json
            health verify --file health.json
            health backup --file respaldo.db [--verified]
            """);
        return args.Length < 2 ? 1 : 0;
    }

    return args[1].ToLowerInvariant() switch
    {
        "show" or "mostrar" => HealthShow(args),
        "verify" or "verificar" => HealthVerify(args),
        "backup" or "respaldo" => HealthBackup(args),
        _ => Error($"Subcomando de salud desconocido: {args[1]}"),
    };
}

static int HealthShow(string[] args)
{
    var path = Option(args, "--file") ?? Option(args, "--archivo");
    if (string.IsNullOrWhiteSpace(path)) return Error("Falta --file");

    var result = HealthCodec.ReadFile(path);
    if (!result.IsValid) return Error(result.Error);

    var report = result.Report!;
    Console.WriteLine($"Producto: {report.Product} {report.AppVersion} (esquema {report.SchemaVersion})");
    Console.WriteLine($"Generado: {report.GeneratedAt:yyyy-MM-dd HH:mm}");
    if (report.License is { } license)
    {
        Console.WriteLine($"Licencia: {license.Level} · {license.Customer} {license.LicenseId}");
        if (license.SupportUntil is { } until)
            Console.WriteLine($"Soporte hasta: {until:yyyy-MM-dd}");
    }
    if (report.LastBackup is { } backup)
    {
        Console.WriteLine($"Respaldo: {backup.Path} · {backup.Bytes} bytes · verificado={backup.Verified}");
    }
    foreach (var warning in report.Warnings)
        Console.WriteLine($"Aviso: {warning}");
    return 0;
}

static int HealthVerify(string[] args)
{
    var path = Option(args, "--file") ?? Option(args, "--archivo");
    if (string.IsNullOrWhiteSpace(path)) return Error("Falta --file");

    var result = HealthCodec.ReadFile(path);
    if (!result.IsValid) return Error(result.Error);

    Console.WriteLine($"Válido: {result.Report!.Product} {result.Report.AppVersion}");
    return 0;
}

static int HealthBackup(string[] args)
{
    var path = Option(args, "--file") ?? Option(args, "--archivo");
    if (string.IsNullOrWhiteSpace(path)) return Error("Falta --file");

    var summary = HealthCodec.DescribeBackup(
        path,
        args.Any(a => string.Equals(a, "--verified", StringComparison.OrdinalIgnoreCase)));
    Console.WriteLine(JsonSerializer.Serialize(summary, new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    }));
    return 0;
}

static int Manifest(string[] args)
{
    if (args.Length < 2 || args[1] is "-h" or "--help")
    {
        Console.WriteLine("""
            manifest create --product taller --app-version 0.4.0 --schema-version 3
                            --file paquete.zip --url https://... [--notes "..."]
                            [--channel stable] [--private ruta] [--out manifiesto.smlm]
            manifest verify --public llave.pem --file manifiesto.smlm --product taller
            """);
        return args.Length < 2 ? 1 : 0;
    }

    return args[1].ToLowerInvariant() switch
    {
        "create" or "crear" => ManifestCreate(args),
        "verify" or "verificar" => ManifestVerify(args),
        _ => Error($"Subcomando de manifiesto desconocido: {args[1]}"),
    };
}

static int ManifestCreate(string[] args)
{
    var privatePath = Option(args, "--private") ?? Option(args, "--privada")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".sistema-maestro", "private.pem");
    var product = Option(args, "--product") ?? Option(args, "--producto");
    var appVersion = Option(args, "--app-version") ?? Option(args, "--version-app");
    var schemaText = Option(args, "--schema-version") ?? Option(args, "--version-esquema");
    var packageFile = Option(args, "--file") ?? Option(args, "--archivo");
    var sha = Option(args, "--sha256");
    var url = Option(args, "--url") ?? Option(args, "--paquete");
    var notes = Option(args, "--notes") ?? Option(args, "--notas") ?? string.Empty;
    var channel = Option(args, "--channel") ?? Option(args, "--canal") ?? "stable";
    var releasedText = Option(args, "--released-at") ?? Option(args, "--publicado");
    var output = Option(args, "--out") ?? Option(args, "--salida")
        ?? $"manifiesto-{product ?? "producto"}-{appVersion ?? "version"}.smlm";

    if (string.IsNullOrWhiteSpace(product)) return Error("Falta --product");
    if (string.IsNullOrWhiteSpace(appVersion)) return Error("Falta --app-version");
    if (!int.TryParse(schemaText, out var schema) || schema < 0)
        return Error("Falta --schema-version (entero >= 0)");
    if (string.IsNullOrWhiteSpace(url)) return Error("Falta --url");
    if (!File.Exists(privatePath)) return Error($"No existe la llave privada: {privatePath}");

    if (!string.IsNullOrWhiteSpace(packageFile))
    {
        if (!File.Exists(packageFile)) return Error($"No existe el paquete: {packageFile}");
        sha = ManifestCodec.ComputeSha256(packageFile);
    }

    if (string.IsNullOrWhiteSpace(sha)) return Error("Falta --file o --sha256");

    DateOnly? released = null;
    if (!string.IsNullOrWhiteSpace(releasedText))
    {
        if (!DateOnly.TryParseExact(releasedText, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var date))
        {
            return Error("--released-at debe ser yyyy-MM-dd");
        }
        released = date;
    }

    var manifest = new VersionManifest
    {
        Product = product,
        AppVersion = appVersion,
        SchemaVersion = schema,
        ReleasedAt = released ?? DateOnly.FromDateTime(DateTime.Today),
        PackageUrl = url,
        Sha256 = sha,
        Channel = channel,
        Notes = notes,
    };

    var content = ManifestCodec.Create(manifest, File.ReadAllText(privatePath));
    var directory = Path.GetDirectoryName(Path.GetFullPath(output));
    if (!string.IsNullOrWhiteSpace(directory)) Directory.CreateDirectory(directory);
    File.WriteAllText(output, content);

    Console.WriteLine($"Manifiesto: {Path.GetFullPath(output)}");
    Console.WriteLine($"Producto: {manifest.Product}");
    Console.WriteLine($"Versión: {manifest.AppVersion} | esquema {manifest.SchemaVersion}");
    Console.WriteLine($"SHA-256: {manifest.Sha256}");
    return 0;
}

static int ManifestVerify(string[] args)
{
    var publicPath = Option(args, "--public") ?? Option(args, "--publica");
    var filePath = Option(args, "--file") ?? Option(args, "--archivo");
    var product = Option(args, "--product") ?? Option(args, "--producto");

    if (string.IsNullOrWhiteSpace(publicPath) || !File.Exists(publicPath))
        return Error("Falta --public o el archivo no existe");
    if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        return Error("Falta --file o el archivo no existe");
    if (string.IsNullOrWhiteSpace(product))
        return Error("Falta --product");

    var result = ManifestCodec.Verify(File.ReadAllText(filePath), File.ReadAllText(publicPath), product);
    if (!result.IsValid) return Error(result.Error);

    var manifest = result.Manifest!;
    Console.WriteLine($"Válido: {manifest.Product} {manifest.AppVersion}");
    Console.WriteLine($"Esquema: {manifest.SchemaVersion}");
    Console.WriteLine($"Paquete: {manifest.PackageUrl}");
    Console.WriteLine($"SHA-256: {manifest.Sha256}");
    Console.WriteLine($"Canal: {manifest.Channel}");
    return 0;
}

static int Verify(string[] args)
{
    var publicPath = Option(args, "--public") ?? Option(args, "--publica");
    var filePath = Option(args, "--file") ?? Option(args, "--archivo");
    var product = Option(args, "--product") ?? Option(args, "--producto");

    if (string.IsNullOrWhiteSpace(publicPath) || !File.Exists(publicPath))
        return Error("Falta --public o el archivo no existe");
    if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        return Error("Falta --file o el archivo no existe");
    if (string.IsNullOrWhiteSpace(product))
        return Error("Falta --product");

    var result = LicenseCodec.Verify(
        File.ReadAllText(filePath),
        File.ReadAllText(publicPath),
        product);

    if (!result.IsValid)
        return Error(result.Error);

    var license = result.License!;
    Console.WriteLine($"Válida: {license.Customer} ({license.LicenseId})");
    Console.WriteLine($"Producto: {license.Product}");
    Console.WriteLine($"Puestos: {license.Seats}");
    Console.WriteLine($"Emitida: {license.Issued:yyyy-MM-dd}");
    Console.WriteLine($"Soporte hasta: {(license.SupportUntil?.ToString("yyyy-MM-dd") ?? "sin fecha")}");
    if (license.Features.Count > 0)
        Console.WriteLine($"Funciones: {string.Join(", ", license.Features)}");
    return 0;
}

static string? Option(string[] args, string name)
{
    for (var i = 0; i < args.Length - 1; i++)
    {
        if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
            return args[i + 1];
    }
    return null;
}

static int Error(string message)
{
    Console.Error.WriteLine("Error: " + message);
    return 1;
}

static void Help()
{
    Console.WriteLine("""
        sistema-maestro — licencias offline

          keygen  [--private ruta] [--public ruta]
          issue   --product taller --customer "Taller X" --license-id T-001
                  [--seats 1] [--support-until 2027-11-30]
                  [--features "taller,whatsapp"] [--notes "..."]
                  [--private ruta] [--out licencia.sml]
          verify  --public llave.pem --file licencia.sml --product taller

          manifest create --product taller --app-version 0.4.0 --schema-version 3
                          --file paquete.zip --url https://... --private ruta
          manifest verify --public llave.pem --file manifiesto.smlm --product taller

        La llave privada nunca se guarda en el repositorio.
        """);
}
