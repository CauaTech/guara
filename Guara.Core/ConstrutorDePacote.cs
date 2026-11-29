using System.Buffers;
using System.Buffers.Binary;
using System.Text;

namespace Guara.Core;

/// <summary>Resumo da construção de um pacote de base.</summary>
public sealed class RelatorioCompilacao
{
    public long LinhasLidas { get; internal set; }
    public long HashesValidos { get; internal set; }
    public long LinhasIgnoradas { get; internal set; }
    public int Md5 { get; internal set; }
    public int Sha1 { get; internal set; }
    public int Sha256 { get; internal set; }
    public long BytesSaida { get; internal set; }
    public TimeSpan Duracao { get; internal set; }
    public long TotalUnicos => (long)Md5 + Sha1 + Sha256;
    public long Duplicados => HashesValidos - TotalUnicos;
}

/// <summary>
/// Monta um pacote .gbase a partir de hashes vindos de qualquer origem
/// (listas em texto ou arquivos de amostra).
///
/// Aguenta mais hashes do que cabe na memória: ordena em blocos que cabem na
/// RAM, despeja o excedente em arquivos temporários e intercala tudo no fim,
/// descartando repetidos. É seguro chamar <see cref="Adicionar"/> de várias
/// threads ao mesmo tempo.
/// </summary>
public sealed class ConstrutorDePacote : IDisposable
{
    /// <summary>Hashes por bloco antes de despejar em disco (~128 MB de buffer).</summary>
    private const int HashesPorBloco = 4_000_000;

    private readonly string _rotulo;
    private readonly string _pastaTemp;
    private readonly Acumulador _md5, _sha1, _sha256;
    private readonly Lock _trava = new();

    public long HashesRecebidos { get; private set; }

    public ConstrutorDePacote(string rotulo)
    {
        _rotulo = rotulo;
        _pastaTemp = Path.Combine(Path.GetTempPath(), "guara-pacote-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(_pastaTemp);
        _md5 = new Acumulador(FormatoBase.TamanhoMd5, _pastaTemp);
        _sha1 = new Acumulador(FormatoBase.TamanhoSha1, _pastaTemp);
        _sha256 = new Acumulador(FormatoBase.TamanhoSha256, _pastaTemp);
    }

    /// <summary>Adiciona um hash em bytes (16, 20 ou 32). Outros tamanhos são ignorados.</summary>
    public bool Adicionar(ReadOnlySpan<byte> hash)
    {
        var chave = new Chave(hash);
        lock (_trava)
        {
            switch (hash.Length)
            {
                case FormatoBase.TamanhoMd5: _md5.Adicionar(chave); break;
                case FormatoBase.TamanhoSha1: _sha1.Adicionar(chave); break;
                case FormatoBase.TamanhoSha256: _sha256.Adicionar(chave); break;
                default: return false;
            }
            HashesRecebidos++;
            return true;
        }
    }

    /// <summary>Adiciona um hash escrito em hexadecimal.</summary>
    public bool AdicionarHex(ReadOnlySpan<char> hex)
    {
        int tamanho = FormatoBase.TamanhoPorHex(hex.Length);
        if (tamanho == 0) return false;

        Span<byte> bytes = stackalloc byte[FormatoBase.TamanhoSha256];
        if (Convert.FromHexString(hex, bytes, out _, out int escritos) != OperationStatus.Done
            || escritos != tamanho) return false;

        return Adicionar(bytes[..tamanho]);
    }

    /// <summary>Adiciona os três hashes de um arquivo de uma vez.</summary>
    public void AdicionarTodos(ResultadoHash hashes)
    {
        AdicionarHex(hashes.Md5);
        AdicionarHex(hashes.Sha1);
        AdicionarHex(hashes.Sha256);
    }

    /// <summary>Ordena, remove repetidos e grava o pacote.</summary>
    public RelatorioCompilacao Finalizar(string saida, CancellationToken cancelamento = default)
    {
        var relatorio = new RelatorioCompilacao { HashesValidos = HashesRecebidos };
        var bytesRotulo = Encoding.UTF8.GetBytes(_rotulo);

        if (!saida.EndsWith(FormatoBase.Extensao, StringComparison.OrdinalIgnoreCase))
            saida += FormatoBase.Extensao;
        var pasta = Path.GetDirectoryName(Path.GetFullPath(saida));
        if (!string.IsNullOrEmpty(pasta)) Directory.CreateDirectory(pasta);

        using (var arquivo = new FileStream(saida, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
        {
            // Cabeçalho com contagens zeradas: o total só é conhecido depois de
            // remover os repetidos, então voltamos aqui no fim.
            arquivo.Write(FormatoBase.Assinatura);
            arquivo.Write(new byte[16]);
            arquivo.Write(bytesRotulo);

            relatorio.Md5 = ParaInt(_md5.Escrever(arquivo, cancelamento), "MD5");
            relatorio.Sha1 = ParaInt(_sha1.Escrever(arquivo, cancelamento), "SHA-1");
            relatorio.Sha256 = ParaInt(_sha256.Escrever(arquivo, cancelamento), "SHA-256");

            Span<byte> contagens = stackalloc byte[16];
            BinaryPrimitives.WriteInt32LittleEndian(contagens[0..4], relatorio.Md5);
            BinaryPrimitives.WriteInt32LittleEndian(contagens[4..8], relatorio.Sha1);
            BinaryPrimitives.WriteInt32LittleEndian(contagens[8..12], relatorio.Sha256);
            BinaryPrimitives.WriteInt32LittleEndian(contagens[12..16], bytesRotulo.Length);
            arquivo.Position = 8;
            arquivo.Write(contagens);
        }

        relatorio.BytesSaida = new FileInfo(saida).Length;
        return relatorio;
    }

    private static int ParaInt(long quantidade, string tipo) =>
        quantidade <= int.MaxValue
            ? (int)quantidade
            : throw new NotSupportedException(
                $"O pacote tem {quantidade:N0} hashes {tipo}, acima do limite de {int.MaxValue:N0} por pacote. " +
                "Divida as listas em mais de um pacote.");

    public void Dispose()
    {
        _md5.Dispose(); _sha1.Dispose(); _sha256.Dispose();
        try { Directory.Delete(_pastaTemp, recursive: true); } catch { /* temporários */ }
    }

    /// <summary>
    /// Um hash de até 32 bytes como quatro inteiros em big-endian: comparar os
    /// inteiros na ordem dá exatamente a ordem lexicográfica dos bytes, o que
    /// torna a ordenação muito mais rápida do que comparar vetor a vetor.
    /// </summary>
    internal readonly struct Chave : IComparable<Chave>, IEquatable<Chave>
    {
        private readonly ulong _a, _b, _c, _d;

        public Chave(ReadOnlySpan<byte> bytes)
        {
            Span<byte> completo = stackalloc byte[32];
            completo.Clear();
            bytes.CopyTo(completo);
            _a = BinaryPrimitives.ReadUInt64BigEndian(completo[0..8]);
            _b = BinaryPrimitives.ReadUInt64BigEndian(completo[8..16]);
            _c = BinaryPrimitives.ReadUInt64BigEndian(completo[16..24]);
            _d = BinaryPrimitives.ReadUInt64BigEndian(completo[24..32]);
        }

        public void Escrever(Span<byte> destino)
        {
            Span<byte> completo = stackalloc byte[32];
            BinaryPrimitives.WriteUInt64BigEndian(completo[0..8], _a);
            BinaryPrimitives.WriteUInt64BigEndian(completo[8..16], _b);
            BinaryPrimitives.WriteUInt64BigEndian(completo[16..24], _c);
            BinaryPrimitives.WriteUInt64BigEndian(completo[24..32], _d);
            completo[..destino.Length].CopyTo(destino);
        }

        public int CompareTo(Chave outro)
        {
            if (_a != outro._a) return _a < outro._a ? -1 : 1;
            if (_b != outro._b) return _b < outro._b ? -1 : 1;
            if (_c != outro._c) return _c < outro._c ? -1 : 1;
            if (_d != outro._d) return _d < outro._d ? -1 : 1;
            return 0;
        }

        public bool Equals(Chave outro) => _a == outro._a && _b == outro._b && _c == outro._c && _d == outro._d;
        public override bool Equals(object? obj) => obj is Chave c && Equals(c);
        public override int GetHashCode() => HashCode.Combine(_a, _b, _c, _d);
    }

    /// <summary>
    /// Junta os hashes de um tamanho, ordenando em blocos que cabem na RAM e
    /// despejando o excedente em arquivos temporários; no fim intercala tudo
    /// e grava ordenado, sem repetição.
    /// </summary>
    private sealed class Acumulador(int tamanho, string pastaTemp) : IDisposable
    {
        private readonly List<string> _blocos = [];
        private Chave[] _buffer = new Chave[1 << 16];
        private int _usados;

        public void Adicionar(Chave chave)
        {
            if (_usados == _buffer.Length)
            {
                if (_buffer.Length < HashesPorBloco)
                    Array.Resize(ref _buffer, Math.Min(_buffer.Length * 4, HashesPorBloco));
                else
                    DespejarEmDisco();
            }
            _buffer[_usados++] = chave;
        }

        private void DespejarEmDisco()
        {
            Array.Sort(_buffer, 0, _usados);
            var caminho = Path.Combine(pastaTemp, $"bloco-{tamanho}-{_blocos.Count}.tmp");
            using (var fluxo = new FileStream(caminho, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
            {
                Span<byte> bytes = stackalloc byte[tamanho];
                for (int i = 0; i < _usados; i++)
                {
                    _buffer[i].Escrever(bytes);
                    fluxo.Write(bytes);
                }
            }
            _blocos.Add(caminho);
            _usados = 0;
        }

        /// <summary>Grava tudo ordenado e sem repetição. Retorna quantos hashes únicos saíram.</summary>
        public long Escrever(Stream destino, CancellationToken cancelamento)
        {
            if (_blocos.Count == 0)
            {
                Array.Sort(_buffer, 0, _usados);
                long gravados = 0;
                Chave? anterior = null;
                Span<byte> bytes = stackalloc byte[tamanho];
                for (int i = 0; i < _usados; i++)
                {
                    if (anterior is { } ant && ant.Equals(_buffer[i])) continue;
                    _buffer[i].Escrever(bytes);
                    destino.Write(bytes);
                    anterior = _buffer[i];
                    gravados++;
                }
                return gravados;
            }

            if (_usados > 0) DespejarEmDisco();
            return Intercalar(destino, cancelamento);
        }

        private long Intercalar(Stream destino, CancellationToken cancelamento)
        {
            var leitores = _blocos.Select(b => new LeitorDeBloco(b, tamanho)).ToList();
            try
            {
                var fila = new PriorityQueue<int, Chave>();
                for (int i = 0; i < leitores.Count; i++)
                    if (leitores[i].TentarLer(out var primeira)) fila.Enqueue(i, primeira);

                long gravados = 0;
                Chave? anterior = null;
                Span<byte> bytes = stackalloc byte[tamanho];

                while (fila.TryDequeue(out int indice, out var atual))
                {
                    cancelamento.ThrowIfCancellationRequested();

                    if (anterior is not { } ant || !ant.Equals(atual))
                    {
                        atual.Escrever(bytes);
                        destino.Write(bytes);
                        anterior = atual;
                        gravados++;
                    }

                    if (leitores[indice].TentarLer(out var proxima)) fila.Enqueue(indice, proxima);
                }
                return gravados;
            }
            finally
            {
                foreach (var leitor in leitores) leitor.Dispose();
            }
        }

        public void Dispose()
        {
            _buffer = [];
            _usados = 0;
        }
    }

    /// <summary>Lê um bloco temporário ordenado, um hash por vez.</summary>
    private sealed class LeitorDeBloco(string caminho, int tamanho) : IDisposable
    {
        private readonly FileStream _fluxo = new(caminho, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20);
        private readonly byte[] _bytes = new byte[tamanho];

        public bool TentarLer(out Chave chave)
        {
            int lidos = _fluxo.ReadAtLeast(_bytes, tamanho, throwOnEndOfStream: false);
            if (lidos < tamanho) { chave = default; return false; }
            chave = new Chave(_bytes);
            return true;
        }

        public void Dispose() => _fluxo.Dispose();
    }
}
