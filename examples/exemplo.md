# Exemplo de Markdown

Este arquivo serve para testar o visualizador com um estilo inspirado no preview do VS Code. Ele cobre todos os recursos suportados pelo parser interno.

## Indice

- [Titulos](#titulos)
- [Paragrafos e quebras](#paragrafos-e-quebras)
- [Enfase](#enfase)
- [Marca de destaque em aspas simples](#marca-de-destaque-em-aspas-simples)
- [Codigo inline](#codigo-inline)
- [Listas nao ordenadas](#listas-nao-ordenadas)
- [Listas ordenadas](#listas-ordenadas)
- [Blocos de citacao](#blocos-de-citacao)
- [Linha horizontal](#linha-horizontal)
- [Links](#links)
- [Imagens](#imagens)
- [Tabelas](#tabelas)
- [Blocos de codigo](#blocos-de-codigo)
- [Limites conhecidos](#limites-conhecidos)

## Titulos

# Titulo nivel 1
## Titulo nivel 2
### Titulo nivel 3
#### Titulo nivel 4
##### Titulo nivel 5
###### Titulo nivel 6

## Paragrafos e quebras

Este e um paragrafo simples. Linhas consecutivas sao unidas em um unico paragrafo pelo parser.

Este e outro paragrafo, separado por uma linha em branco. Caracteres como <, > e & sao escapados automaticamente: <script>alert(1)</script> aparece como texto, nao como HTML.

## Enfase

- Negrito com asteriscos: **texto em negrito**
- Negrito com underlines: __texto em negrito__
- Italico com asterisco: *texto em italico*
- Italico com underline: _texto em italico_
- Combinado: **negrito e *italico* juntos**

## Marca de destaque em aspas simples

Palavras entre aspas simples ganham um marcador cinza claro, como um marca-texto: 'destaque', 'atencao' e 'revisar antes de publicar'.

Funciona no meio da frase: o campo 'nome do cliente' e obrigatorio para gerar a 'nota fiscal'.

## Codigo inline

Codigo inline usa crase: `Console.WriteLine()`, `SELECT * FROM usuarios` e `git status`.

Aspas simples dentro de codigo inline nao viram marca: `'nao destacado aqui'` continua como codigo.

## Listas nao ordenadas

Com hifen:

- Primeiro item
- Segundo item
- Terceiro item

Com sinal de soma:

+ Item com soma um
+ Item com soma dois

Com asterisco:

* Item com asterisco um
* Item com asterisco dois

## Listas ordenadas

1. Primeiro passo
2. Segundo passo
3. Terceiro passo

## Blocos de citacao

> Blocos de citacao tambem aparecem com a lateral destacada.

> Segunda citacao em linhas separadas.
> Continua no mesmo bloco enquanto as linhas comecam com >.

## Linha horizontal

Texto acima da linha.

---

Texto abaixo da linha.

## Links

- Link HTTPS: [OpenAI](https://openai.com)
- Link HTTPS com caminho: [Documentacao](https://example.test/docs/guia)
- Link de e-mail: [Fale conosco](mailto:contato@example.test)
- Ancora interna: [Voltar aos titulos](#titulos)
- Link relativo local: [Outro documento](docs/guia.md)
- Link bloqueado por seguranca (esquema javascript): [nao clique](javascript:alert(1))
- Link bloqueado por seguranca (esquema data): [nao clique](data:text/html;base64,PGI+)
- URL com parenteses: prefira codificar como `%28` e `%29`: [doc](https://example.test/a_%28b%29)

## Imagens

Imagem relativa local (permitida):

![Diagrama local](images/diagrama.png)

Imagem fora da pasta (bloqueada por seguranca):

![Arquivo externo](../segredo.png)

Imagem remota (bloqueada por seguranca, nao gera requisicao automatica):

![Pixel remoto](https://example.test/pixel.png)

## Tabelas

Tabela simples:

| Coluna | Descricao |
| --- | --- |
| Tabela | Renderizada com bordas |
| Tema | Claro e escuro |

Tabela com tres colunas:

| Nome | Idade | Cidade |
| --- | --- | --- |
| Ana | 30 | Sao Paulo |
| Bruno | 25 | Recife |
| Carla | 41 | Curitiba |

Tabela com pipe escapado (fica na mesma celula):

| Campo | Valor |
| --- | --- |
| Expressao | a \| b significa "a ou b" |
| Preco | 10 \| 20 \| 30 |

## Blocos de codigo

Bloco C# com realce de palavras-chave, strings e numeros:

```csharp
public static void Main()
{
    var nome = "Markdown Viewer";
    int total = 42;
    Console.WriteLine(nome + " - " + total);
}
```

Bloco JavaScript com URL dentro de string (permanece um unico token):

```javascript
function carregar(url) {
    const endpoint = "http://example.test/1";
    // comentario de linha
    return url || endpoint;
}
```

Bloco SQL:

```sql
SELECT id, nome, email
FROM usuarios
WHERE ativo = 1
ORDER BY nome;
```

Bloco HTML com realce de tags e atributos:

```html
<section class="card">
    <h1>Titulo</h1>
    <p>Texto em HTML.</p>
    <!-- comentario -->
</section>
```

Bloco CSS:

```css
.card {
    display: flex;
    background: #ffffff;
    color: #24292f;
    margin: 16px;
}
```

Bloco PHP:

```php
function soma($a, $b) {
    // retorna a soma
    return $a + $b;
}
```

Bloco PowerShell:

```powershell
function Get-Arquivos {
    param($caminho)
    Get-ChildItem $caminho | Write-Host
}
```

Bloco JSON:

```json
{
    "nome": "Sistema DM8",
    "ativo": true,
    "tentativas": 3
}
```

Bloco ENV/INI com realce de chaves, valores e comentarios:

```env
# Configuracao da aplicacao
APP_ENV=production
APP_DEBUG=false
DB_HOST=localhost
DB_PORT=3306
DB_DATABASE=sistemadm8
MAIL_FROM_NAME="Sistema DM8"
```

Bloco sem linguagem (texto puro, sem realce):

```
Apenas texto entre cercas, sem linguagem especificada.
Segunda linha do bloco.
```

## Limites conhecidos

- Escapes inline como `\*` nao sao expandidos: a enfase ainda pode aplicar dentro das barras.
- URLs com parenteses balanceados sao truncadas no primeiro `)`; use `%28` e `%29`.
- Listas aninhadas complexas, HTML misturado e extensoes especificas de GitHub renderizam parcialmente.
- Imagens remotas e caminhos fora da pasta do documento sao bloqueados por seguranca.
