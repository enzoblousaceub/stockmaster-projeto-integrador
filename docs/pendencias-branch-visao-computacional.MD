# Pendências: branch `feat/cadastro-por-foto` (visão computacional)

A branch entrega o **cadastro de produto por foto** (Gemini) e a **taxonomia de vestuário** com os campos de gênero e cor. O código está pronto e testado localmente (138 testes passando). Para **entrar na `main` e funcionar em produção** faltam as etapas abaixo.

Requisitos do sistema, com status de cada item: `docs/requisitos-sistema.md`.

## Situação atual

| Item | Estado |
|---|---|
| Botão "Preencher por foto" e endpoint `POST /api/products/analyze-image` | Feito |
| Taxonomia de vestuário, gênero e cor (migration `AddGenderColor`) | Feito |
| Modelo de reserva, limite de 30 análises por usuário por hora | Feito |
| Documento de requisitos (`.md` e `.pdf`) | Feito |
| `git push` e Pull Request | **Pendente** |
| Testar no navegador e no celular (câmera, visual dos campos novos) | **Pendente** |
| Variáveis do Gemini no Render | **Pendente (sem elas a foto responde 503 em produção)** |
| Trocar a chave do Gemini que ficou exposta no chat | **Pendente (segurança)** |
| Medir a taxa de acerto da IA com dataset | **Pendente** |

## 1. Push e Pull Request

A branch tem 3 commits à frente da `main`, ainda só locais:

1. `feat: cadastro de produto por foto com Gemini`
2. `feat: taxonomia de vestuario e campos de genero e cor`
3. `docs: requisitos funcionais e nao funcionais do Stock Master`

```bash
git push -u origin feat/cadastro-por-foto
```

Depois, abrir o PR para a `main`. A migration é aditiva (duas colunas opcionais), então os produtos existentes não são afetados.

## 2. Teste manual (navegador e celular)

Não foi possível testar a interface gráfica durante o desenvolvimento. Conferir:

- [ ] Em **Novo produto**, o botão "Preencher por foto" aparece (e **não** aparece na edição).
- [ ] No **celular**, o botão abre a câmera traseira. No computador, abre o seletor de arquivos.
- [ ] A foto preenche nome, descrição, categoria, gênero e cor, com a marca "Sugerido por IA", que some ao editar o campo.
- [ ] Quantidade, preço e estoque mínimo **não** são alterados pela foto.
- [ ] Os campos **Gênero** e **Cor** salvam e aparecem na lista e na pré-visualização ("Masculino · Preto").
- [ ] Escolher "Não informado" no gênero salva sem erro.
- [ ] Como **Visualizador**, o botão e as rotas de escrita não aparecem.
- [ ] Erros: foto sem produto (422), arquivo que não é imagem (415) e serviço sem chave (503) mostram mensagem clara, e o cadastro manual continua funcionando.
- [ ] Tema claro e escuro, e layout no celular.

Para rodar localmente, ver a seção "Ambiente local" abaixo.

## 3. Variáveis de ambiente no Render

Em **Render → `estoque-master` → Environment**:

| Variável | Valor | Observação |
|---|---|---|
| `Gemini__ApiKey` | Chave do Google AI Studio (segredo) | Sem ela, `analyze-image` responde 503 |
| `Gemini__Model` | `gemini-flash-lite-latest` | Modelo principal (rápido, 1,5 a 3 s) |
| `Gemini__FallbackModel` | `gemini-flash-latest` | Usado se o principal estiver sobrecarregado |
| `Gemini__MaxPerUserPerHour` | `30` (opcional) | Protege a cota gratuita |

> Nunca coloque a chave no repositório, em chat ou em issue. Ela vai só no painel do Render.

## 4. Trocar a chave do Gemini (segurança)

A chave usada nos testes foi colada no chat e deve ser considerada exposta.

1. Gerar uma chave nova em https://aistudio.google.com/apikey.
2. Revogar a antiga no mesmo painel.
3. Atualizar `Gemini__ApiKey` no `.env` local e no Render.

## 5. Medir a qualidade da IA

Hoje não há número de acerto: só testes pontuais com poucas fotos. O gênero é o campo mais incerto (o modelo tende a responder "Unissex").

- [ ] Baixar o dataset **Fashion Product Images** (Kaggle, cerca de 44 mil fotos, com gênero, tipo e cor). Precisa de conta e do token da API do Kaggle.
- [ ] Separar de 150 a 300 imagens com a resposta correta, **mais pelo menos 50 fotos reais do estoque** (as do dataset são de estúdio e mais fáceis).
- [ ] Criar um script de avaliação que mede a taxa de acerto de **tipo, gênero e cor**.
- [ ] Se algum tipo errar com frequência, ajustar o prompt (exemplos no prompt) e medir de novo.
- [ ] Só se ainda não bastar: avaliar embeddings (CLIP/SigLIP) com busca por vizinhos, usando o próprio catálogo. Ver `docs/features-ia.md`.

> Antes de usar um dataset em algo comercial, conferir a licença. O DeepFashion, por exemplo, é de uso não comercial.

## 6. Decisões em aberto

| Decisão | Contexto |
|---|---|
| **Variações de produto** | Hoje "Camiseta preta M" e "Camiseta preta G" são produtos separados, sem campo de tamanho. Uma grade de tamanhos é uma mudança grande no modelo de dados. |
| **Privacidade no plano gratuito** | O Google pode usar os dados enviados no plano gratuito do Gemini. Por isso as fotos devem ser só de peças de estoque, sem pessoas. Para dados sensíveis, migrar para plano pago ou outro provedor (a interface `IVisionService` facilita a troca). |
| **Leitura de código de barras** | Complemento gratuito e mais preciso que a foto para itens com etiqueta. |

## Ambiente local (referência)

Preparado fora do repositório, em `~/.local/`: .NET 10, Node e um PostgreSQL 17 sem Docker. Os testes de integração usam `TEST_POSTGRES_CONNECTION` quando não há Docker.

```bash
source ~/.local/stockmaster-tools/env.sh
set -a; . ./.env; set +a                 # DATABASE_URL, Gemini__*, Auth__*
cd backend && dotnet run --urls http://localhost:8080
```

O backend serve o frontend compilado em `backend/wwwroot` (que está no `.gitignore`), então o app inteiro fica em http://localhost:8080. Para recompilar o frontend: `cd frontend && npx ng build --configuration development`.
