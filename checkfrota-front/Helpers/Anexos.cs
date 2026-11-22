namespace checkfrota_front.Helpers;

/// <summary>
/// Escolha e validação de arquivos enviados à API (que os guarda no Cloudinary): comprovantes
/// (foto ou PDF) e fotos de ocorrências.
/// </summary>
public static class Anexos
{
    // Mesmo limite validado pela API (plano gratuito do Cloudinary).
    public const long TamanhoMaximo = 10 * 1024 * 1024;

    private static readonly string[] ExtensoesComprovante = [".jpg", ".jpeg", ".png", ".pdf"];
    private static readonly string[] ExtensoesFoto = [".jpg", ".jpeg", ".png"];

    private static readonly FilePickerFileType TiposComprovante = new(new Dictionary<DevicePlatform, IEnumerable<string>>
    {
        { DevicePlatform.Android, ["image/jpeg", "image/png", "application/pdf"] },
        { DevicePlatform.iOS, ["public.jpeg", "public.png", "com.adobe.pdf"] },
        { DevicePlatform.MacCatalyst, ["public.jpeg", "public.png", "com.adobe.pdf"] },
        { DevicePlatform.WinUI, ExtensoesComprovante },
    });

    /// <summary>
    /// Pergunta se o usuário quer fotografar ou escolher um arquivo (JPG, PNG ou PDF).
    /// Nulo quando ele cancela. Pode lançar <see cref="PermissionException"/> (câmera negada).
    /// </summary>
    public static async Task<FileResult?> EscolherComprovanteAsync(string titulo = "Anexar comprovante")
    {
        const string tirarFoto = "Tirar foto";
        const string escolherArquivo = "Escolher arquivo (JPG, PNG ou PDF)";

        var opcoes = MediaPicker.Default.IsCaptureSupported
            ? new[] { tirarFoto, escolherArquivo }
            : new[] { escolherArquivo };

        var escolha = await Shell.Current.DisplayActionSheetAsync(titulo, "Cancelar", null, opcoes);

        return await GuardarAsync(escolha switch
        {
            tirarFoto => await MediaPicker.Default.CapturePhotoAsync(OpcoesFoto()),
            escolherArquivo => await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = "Selecione o comprovante",
                FileTypes = TiposComprovante,
            }),
            _ => null,
        });
    }

    /// <summary>
    /// Pergunta se o usuário quer fotografar ou escolher uma foto da galeria.
    /// Nulo quando ele cancela. Pode lançar <see cref="PermissionException"/> (câmera negada).
    /// </summary>
    public static async Task<FileResult?> EscolherFotoAsync(string titulo)
    {
        const string tirarFoto = "Tirar foto";
        const string escolherGaleria = "Escolher da galeria";

        var opcoes = MediaPicker.Default.IsCaptureSupported
            ? new[] { tirarFoto, escolherGaleria }
            : new[] { escolherGaleria };

        var escolha = await Shell.Current.DisplayActionSheetAsync(titulo, "Cancelar", null, opcoes);

        return await GuardarAsync(escolha switch
        {
            tirarFoto => await MediaPicker.Default.CapturePhotoAsync(OpcoesFoto()),
            escolherGaleria => (await MediaPicker.Default.PickPhotosAsync(OpcoesFoto())).FirstOrDefault(),
            _ => null,
        });
    }

    private static readonly string PastaSelecionados = Path.Combine(FileSystem.AppDataDirectory, "anexos-selecionados");

    /// <summary>
    /// Copia o arquivo escolhido para a pasta do app. O seletor e a câmera entregam um arquivo na
    /// pasta de cache, que o Android apaga sozinho quando falta espaço no aparelho: com o formulário
    /// ainda aberto, a foto sumia antes do envio e o registro falhava.
    /// </summary>
    private static async Task<FileResult?> GuardarAsync(FileResult? escolhido)
    {
        if (escolhido is null) return null;

        LimparSelecionadosAntigos();

        // Uma subpasta por arquivo mantém o nome original, que aparece no formulário.
        var pasta = Path.Combine(PastaSelecionados, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(pasta);
        var destino = Path.Combine(pasta, Path.GetFileName(escolhido.FileName));

        await using (var origem = await escolhido.OpenReadAsync())
        await using (var copia = File.Create(destino))
        {
            await origem.CopyToAsync(copia);
        }

        return new FileResult(destino, ObterContentType(escolhido));
    }

    /// <summary>
    /// Apaga as cópias de mais de dois dias. Até lá o arquivo já foi enviado ou copiado para a fila
    /// offline, que guarda a própria cópia.
    /// </summary>
    private static void LimparSelecionadosAntigos()
    {
        if (!Directory.Exists(PastaSelecionados)) return;

        foreach (var pasta in Directory.GetDirectories(PastaSelecionados))
        {
            if (Directory.GetCreationTimeUtc(pasta) > DateTime.UtcNow.AddDays(-2)) continue;

            try
            {
                Directory.Delete(pasta, recursive: true);
            }
            catch (IOException)
            {
                // Arquivo em uso: fica para a próxima limpeza.
            }
        }
    }

    // Uma foto por vez, reduzida antes do envio: ainda dá para ver os detalhes do problema e o
    // upload fica leve para quem está na estrada com dados móveis.
    private static MediaPickerOptions OpcoesFoto() => new()
    {
        SelectionLimit = 1,
        MaximumWidth = 2048,
        MaximumHeight = 2048,
        CompressionQuality = 85,
    };

    /// <summary>Mensagem de erro quando o arquivo não pode ser enviado, ou nulo se está ok.</summary>
    public static async Task<string?> ValidarAsync(FileResult arquivo, bool somenteImagem = false)
    {
        var extensao = Path.GetExtension(arquivo.FileName).ToLowerInvariant();

        if (somenteImagem && !ExtensoesFoto.Contains(extensao))
        {
            return "A foto deve ser uma imagem JPG ou PNG.";
        }

        if (!ExtensoesComprovante.Contains(extensao))
        {
            return "O comprovante deve ser uma imagem (JPG, JPEG, PNG) ou um PDF.";
        }

        await using var stream = await arquivo.OpenReadAsync();
        if (stream.CanSeek && stream.Length > TamanhoMaximo)
        {
            return somenteImagem ? "A foto deve ter no máximo 10 MB." : "O comprovante deve ter no máximo 10 MB.";
        }

        return null;
    }

    public static string ObterContentType(FileResult arquivo)
    {
        if (!string.IsNullOrEmpty(arquivo.ContentType)) return arquivo.ContentType;

        return Path.GetExtension(arquivo.FileName).ToLowerInvariant() switch
        {
            ".pdf" => "application/pdf",
            ".png" => "image/png",
            _ => "image/jpeg",
        };
    }
}
