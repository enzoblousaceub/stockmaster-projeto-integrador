# Resultado da avaliacao da IA (cadastro por foto)

- Fotos na amostra: 163; avaliadas: 163; com resposta: 163; falhas: 0
- Dataset: Fashion Product Images (small), fotos de estudio em baixa resolucao (80x60 a 160x120 px).
- Rotulos do dataset traduzidos para a taxonomia do sistema (ver avaliar_ia.py).

## Taxa de acerto

| Campo | Acertos | Taxa |
|---|---|---|
| Tipo (categoria) | 123/163 | 75.5% |
| Genero (estrito) | 119/163 | 73.0% |
| Genero (acerto ou 'Unissex') | 157/163 | 96.3% |
| Cor | 98/152 | 64.5% |

Cor so e avaliada quando a cor do dataset tem equivalente na nossa lista.

## Acerto de tipo por categoria

| Tipo correto | Fotos | Acertos | Taxa |
|---|---|---|---|
| Chapéu | 3 | 0 | 0.0% |
| Pijama | 4 | 0 | 0.0% |
| Sapatilha | 4 | 0 | 0.0% |
| Cardigã | 4 | 1 | 25.0% |
| Moletom | 4 | 1 | 25.0% |
| Sapato | 4 | 1 | 25.0% |
| Short | 4 | 1 | 25.0% |
| Suéter | 4 | 1 | 25.0% |
| Blazer | 4 | 2 | 50.0% |
| Corta-vento | 4 | 2 | 50.0% |
| Anel | 4 | 3 | 75.0% |
| Calcinha | 4 | 3 | 75.0% |
| Cinto | 4 | 3 | 75.0% |
| Cueca | 4 | 3 | 75.0% |
| Jaqueta | 4 | 3 | 75.0% |
| Legging | 4 | 3 | 75.0% |
| Luva | 4 | 3 | 75.0% |
| Mochila | 4 | 3 | 75.0% |
| Sandália | 4 | 3 | 75.0% |
| Boné | 4 | 3 | 75.0% |
| Bolsa | 4 | 4 | 100.0% |
| Brinco | 4 | 4 | 100.0% |
| Cachecol | 4 | 4 | 100.0% |
| Calça | 4 | 4 | 100.0% |
| Calça jeans | 4 | 4 | 100.0% |
| Camiseta | 4 | 4 | 100.0% |
| Carteira | 4 | 4 | 100.0% |
| Chinelo | 4 | 4 | 100.0% |
| Colar | 4 | 4 | 100.0% |
| Colete | 4 | 4 | 100.0% |
| Gravata | 4 | 4 | 100.0% |
| Macacão | 4 | 4 | 100.0% |
| Meia | 4 | 4 | 100.0% |
| Pulseira | 4 | 4 | 100.0% |
| Saia | 4 | 4 | 100.0% |
| Tênis | 4 | 4 | 100.0% |
| Vestido | 4 | 4 | 100.0% |
| Óculos | 4 | 4 | 100.0% |
| Camisa | 4 | 4 | 100.0% |
| Relógio | 4 | 4 | 100.0% |
| Sutiã | 4 | 4 | 100.0% |

## Erros mais comuns: tipo

| Correto | IA respondeu | Vezes |
|---|---|---|
| Chapéu | Gorro | 3 |
| Sapato | Sandália | 3 |
| Short | Bermuda | 3 |
| Cardigã | Colete | 2 |
| Corta-vento | Jaqueta | 2 |
| Pijama | Conjunto | 2 |
| Sapatilha | Sandália | 2 |
| Sapatilha | Chinelo | 2 |
| Blazer | Terno | 1 |
| Cueca | Sunga | 1 |

## Erros mais comuns: genero

| Correto | IA respondeu | Vezes |
|---|---|---|
| Masculino | Unissex | 29 |
| Feminino | Unissex | 7 |
| Infantil | Feminino | 2 |
| Infantil | Unissex | 2 |
| Unissex | Masculino | 1 |
| Masculino | Feminino | 1 |
| Infantil | Masculino | 1 |
| Feminino | Infantil | 1 |

## Erros mais comuns: cor

| Correto | IA respondeu | Vezes |
|---|---|---|
| Black | Estampado | 8 |
| Blue | Estampado | 4 |
| Blue | Azul-marinho | 4 |
| Grey | Estampado | 4 |
| White | Estampado | 3 |
| Pink | Estampado | 2 |
| Black | Multicolorido | 2 |
| Grey | Preto | 2 |
| Red | Dourado | 1 |
| Black | Dourado | 1 |
