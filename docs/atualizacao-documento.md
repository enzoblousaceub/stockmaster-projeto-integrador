# Sugestões de atualização do documento "Estoque Master"

Texto sugerido para alinhar o documento do Projeto Integrador ao que está implementado na `main` (sistema para loja de roupas, com vendas e grade de tamanhos).

## 6. Recursos-Chave (Business Model Canvas)
Substituir a stack:
- Backend: C#/.NET 10 (ASP.NET Core), Entity Framework Core
- Frontend: Angular 21 / PWA (Angular Material)
- Banco de Dados: PostgreSQL 17 (Docker no desenvolvimento, Supabase em produção)
- Hospedagem: Render (Docker), com testes e deploy automático pelo GitHub Actions

## 7.1 EAP
- 1.4.2 Frontend (Angular/PWA)
- 1.4.3 Integração com banco (PostgreSQL)

## 9.1 Requisitos funcionais: situação
| Requisito | Situação |
|---|---|
| RF001 Cadastro (nome, descrição, categoria, custo) | Implementado (também marca, preço de venda e grade de tamanho × material, com saldo e mínimo por variação) |
| RF002 Identificação única automática | Implementado (Id único; o código `#0001` aparece na auditoria, mas hoje não é exibido nas telas) |
| RF003 Upload de imagens | Implementado (1 imagem por produto, JPEG/PNG/WebP até 2 MB; no celular, câmera ou galeria) |
| RF004 Validação de campos | Implementado (front e back) |
| RF005 Edição e exclusão | Implementado (com confirmação na exclusão e auditoria; ao excluir, as peças em estoque saem como ajuste; a edição não apaga vendas feitas com a tela aberta) |
| RF006 Entrada com quantidade e data | Implementado (tela "Chegou mercadoria", com a data do momento; a API também aceita data informada) |
| RF007 Saída com quantidade e motivo | Implementado (a venda grava o motivo "Venda"; a tela "Saída sem venda" registra perda, defeito, uso interno, devolução ou outro motivo). Não permite saldo negativo, nem no banco |
| RF008 Atualização automática do saldo | Implementado (saldo de cada variação = soma do histórico) |
| RF009 Estoque atual em tempo real | Implementado (por produto e por tamanho) |
| RF010 Previsão de ruptura | Implementado (por produto, com a média diária de vendas no período de 7, 30 ou 90 dias) |
| RF011 Recomendação de compra | Implementado (por tamanho: vendas de 30 dias + mínimo − saldo; todo tamanho esgotado ou no mínimo aparece) |
| RF012 Reconhecimento por imagem | Futuro |
| RF013 Chatbot | Futuro (planejado em `docs/features-ia.md`) |

Requisitos adicionais implementados (sugestão de inclusão):
- **RF014 – Perfis de acesso:** Admin, exibido como Dono (acesso total); Operador, exibido como Vendedor (vê produtos, registra vendas e desfaz as próprias); e Visualizador, exibido como Consulta (somente leitura, com relatórios). Só o Dono vê custo e margem, nas telas e na API.
- **RF015 – Conferência de estoque:** o Admin informa o saldo contado e o sistema registra a diferença como ajuste. Hoje existe só na API; nas telas, a correção é feita editando o produto.
- **RF016 – Relatórios de movimentação:** entradas/saídas por período, mais vendidos, produtos parados, valor do estoque e vendas e margem estimadas (com o preço e o custo do dia da venda). Custo e margem só para o Dono. Perdas contam como saída, não como venda.
- **RF017 – Auditoria:** registro de quem criou, editou ou excluiu produtos e de ações em usuários (consulta pela API, ainda sem tela).
- **RF018 – Grade de produto:** variações de tamanho × material, com saldo e estoque mínimo próprios.
- **RF019 – Venda de balcão:** sacola com várias peças e forma de pagamento (Dinheiro, Pix, Débito ou Crédito), gravada por inteiro ou não gravada.
- **RF020 – Desfazer venda:** até 5 minutos depois, por quem vendeu ou por um Admin, mantendo o histórico.
- **RF021 – Alertas de reposição:** lista dos tamanhos esgotados ou no mínimo.
- **RF022 – Gestão da equipe:** convite com código de uso único, perfis, redefinição de acesso, desbloqueio e desativação. O envio por e-mail depende da configuração do Resend; sem ela, o Admin repassa o código.

## 9.2 Requisitos não funcionais
- **RNF002 – Responsividade:** o texto atual repete o do RNF003. Sugestão: "A interface deve se adaptar a celulares, tablets e computadores, com navegação inferior no celular e áreas de toque de no mínimo 48 px."
- Sugestão de inclusão: **RNF005 – Segurança:** autenticação por cookie HttpOnly, proteção CSRF, limite de tentativas e senhas com PBKDF2.

## 11. MVP
O texto pode ser mantido (entradas e saídas com histórico, imagens e PWA). Sugestão: acrescentar a venda de balcão e a grade de tamanhos.

## 13. Considerações finais: prioridades
Mover para "concluído": alertas de estoque mínimo, filtros e busca, relatórios de movimentação, predição de ruptura (RF010), recomendação de compra (RF011), venda de balcão e grade de tamanhos.
