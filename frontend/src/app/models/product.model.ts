/** Uma combinação da grade (tamanho x material) com saldo próprio. */
export interface Variant {
  id: number;
  productId: number;
  size: string;
  /** vazio quando o produto não varia por material */
  material: string;
  quantity: number;
  minStock: number;
  sortOrder: number;
  label: string;
}

export interface Product {
  id: number;
  name: string;
  description?: string;
  category: string;
  gender?: string | null;
  color?: string | null;
  brand?: string | null;
  /** soma dos saldos das variações */
  quantity: number;
  price: number;
  /** custo por unidade; a API só envia ao Dono */
  cost?: number;
  /** soma dos mínimos das variações */
  minStock: number;
  variants: Variant[];
  createdAt: string;
  updatedAt: string;
  /** null = sem imagem; muda a cada troca (usado para invalidar o cache da imagem) */
  imageUpdatedAt?: string | null;
}

export interface VariantInput {
  id?: number;
  size: string;
  material: string;
  quantity: number;
  minStock: number;
  /** saldo que a tela mostrava ao abrir (edição): o servidor não apaga vendas feitas no meio tempo */
  expectedQuantity?: number;
}

export interface CreateProduct {
  name: string;
  description?: string;
  category: string;
  gender?: string | null;
  color?: string | null;
  brand?: string | null;
  price: number;
  cost: number;
  variants: VariantInput[];
}

export type UpdateProduct = CreateProduct;

export interface DashboardStats {
  totalProducts: number;
  totalItems: number;
  totalValue: number;
  /** só o Dono recebe */
  totalCost?: number;
  lowStockCount: number;
  outOfStockCount: number;
  categories: number;
}

export type MovementType = 'Entrada' | 'Saida' | 'Ajuste';

export interface Movement {
  id: number;
  productId: number | null;
  productName: string;
  variantId: number | null;
  variantLabel: string | null;
  saleId: number | null;
  paymentMethod: PaymentMethod | null;
  type: MovementType;
  /** variação no saldo (+ entrada, - saída) */
  delta: number;
  quantityAfter: number;
  reason: string | null;
  occurredAt: string;
  createdAt: string;
  createdBy: string | null;
}

/** Entrada/Saida: quantity = unidades. Ajuste: quantity = saldo contado. */
export interface NewMovement {
  type: MovementType;
  variantId?: number;
  quantity: number;
  reason?: string | null;
  occurredAt?: string;
}

export interface MovementResult {
  movement: Movement;
  product: Product;
}

/** Previsão de um tamanho: a reposição é decidida tamanho a tamanho. */
export interface SizeForecast {
  variantId: number;
  label: string;
  quantity: number;
  minStock: number;
  soldQuantity: number;
  avgDailySold: number;
  daysToStockout: number | null;
  suggestedReorder: number;
  needsReorder: boolean;
}

export interface ProductForecast {
  productId: number;
  name: string;
  category: string;
  quantity: number;
  minStock: number;
  price: number;
  /** só o Dono recebe */
  cost?: number;
  soldQuantity: number;
  inQuantity: number;
  avgDailySold: number;
  daysToStockout: number | null;
  stockoutDate: string | null;
  imageUpdatedAt: string | null;
  /** soma das sugestões dos tamanhos */
  suggestedReorder: number;
  needsReorder: boolean;
  sizes: SizeForecast[];
}

/** Custo e margem só vêm para o Dono. */
export interface ReportSummary {
  days: number;
  from: string;
  to: string;
  inQuantity: number;
  /** todas as saídas: vendas, perdas, uso interno... */
  outQuantity: number;
  /** só as vendas */
  soldQuantity: number;
  /** peças vendidas sem preço gravado e de produto já excluído: fora da receita */
  soldWithoutPrice: number;
  adjustments: number;
  movementCount: number;
  stockAtPrice: number;
  revenueEstimate: number;
  stockAtCost?: number;
  potentialMargin?: number;
  marginEstimate?: number;
  daily: { date: string; in: number; out: number }[];
  forecast: ProductForecast[];
  topSellers: { productId: number; name: string; category: string; soldQuantity: number; revenue: number; margin?: number }[];
  stale: { productId: number; name: string; category: string; quantity: number; valueAtPrice: number; valueAtCost?: number; lastSoldAt: string | null }[];
}

/** Vendas de um mês (horário de Brasília). Margem só vem para o Dono. */
export interface MonthPoint {
  year: number;
  /** 1 a 12 */
  month: number;
  pieces: number;
  sales: number;
  revenue: number;
  margin?: number;
}

export interface PeriodTotal {
  /** yyyy-MM-dd */
  from: string;
  to: string;
  pieces: number;
  sales: number;
  revenue: number;
}

/** api/reports/monthly: 24 meses (o atual, em andamento, por último) e o ano até hoje x mesmo período do ano anterior. */
export interface MonthlyReport {
  /** yyyy-MM-dd, dia de hoje na loja */
  today: string;
  months: MonthPoint[];
  yearToDate: PeriodTotal;
  previousYearToDate: PeriodTotal;
}

/** Rótulo exibido para o tipo (a API usa "Saida" sem acento). */
export const MOVEMENT_LABEL: Record<MovementType, string> = { Entrada: 'Entrada', Saida: 'Saída', Ajuste: 'Ajuste' };

/** Saídas que são prejuízo: as únicas em vermelho (venda e as outras saídas ficam neutras). */
export const LOSS_REASONS = ['Perda', 'Peça com defeito'];

export function isLoss(m: Pick<Movement, 'type' | 'reason'>): boolean {
  return m.type === 'Saida' && LOSS_REASONS.includes(m.reason ?? '');
}

/** Selo da movimentação: venda e saída comum neutras, perda/defeito em vermelho com o motivo escrito. */
export function movementChip(m: Pick<Movement, 'type' | 'reason' | 'saleId'>): { css: string; text: string } {
  if (m.type === 'Entrada') return { css: 'chip chip--in', text: 'Entrada' };
  if (m.type === 'Ajuste') return { css: 'chip chip--adj', text: 'Ajuste' };
  if (m.saleId !== null || m.reason === 'Venda') return { css: 'chip chip--sale', text: 'Venda' };
  if (isLoss(m)) return { css: 'chip chip--out', text: m.reason === 'Perda' ? 'Perda' : 'Defeito' };
  return { css: 'chip chip--sale', text: 'Saída' };
}

/** URL da imagem com versão (o navegador pode guardar em cache até a próxima troca). */
export function productImageUrl(p: Pick<Product, 'id' | 'imageUpdatedAt'>): string | null {
  return p.imageUpdatedAt ? `/api/products/${p.id}/image?v=${encodeURIComponent(p.imageUpdatedAt)}` : null;
}

// ---------- grade ----------

export type StockLevel = 'ok' | 'low' | 'out';

export function levelOf(v: Pick<Variant, 'quantity' | 'minStock'>): StockLevel {
  if (v.quantity <= 0) return 'out';
  return v.quantity <= v.minStock ? 'low' : 'ok';
}

/** Materiais da grade na ordem de cadastro ('' = sem material). */
export function materialsOf(p: Pick<Product, 'variants'>): string[] {
  return [...new Set(p.variants.map((v) => v.material))];
}

/** Produto sem grade de verdade (só a variação "Único"). */
export function isSingle(p: Pick<Product, 'variants'>): boolean {
  return p.variants.length === 1 && p.variants[0].size === 'Único' && !p.variants[0].material;
}

/** "40, Jeans" para leitura (o rótulo da API usa ponto médio). */
export function variantText(label: string | null | undefined): string {
  return (label ?? '').replace(' · ', ', ');
}

/** Quanto comprar de cada tamanho: "40: 3; 42: 1" (vazio em tamanho único; o material só aparece se houver mais de um). */
export function reorderText(f: ProductForecast): string {
  if (f.sizes.length === 1) return '';
  const material = (label: string) => label.split(' · ')[1] ?? '';
  const oneMaterial = new Set(f.sizes.map((s) => material(s.label))).size === 1;
  return f.sizes.filter((s) => s.needsReorder)
    .map((s) => `${oneMaterial ? s.label.split(' · ')[0] : s.label.replace(' · ', ' ')}: ${s.suggestedReorder}`).join('; ');
}

/** Duas letras para o quadrado sem foto. */
export function monogram(name: string): string {
  const words = name.trim().split(/\s+/).filter((w) => w.length > 2 || /^[A-Z]/.test(w));
  return ((words[0]?.[0] ?? '') + (words[1]?.[0] ?? '')).toUpperCase() || '?';
}

export interface StockAlert {
  productId: number;
  productName: string;
  brand: string | null;
  category: string;
  imageUpdatedAt: string | null;
  variantId: number;
  variantLabel: string;
  quantity: number;
  minStock: number;
}

// ---------- vendas ----------

export type PaymentMethod = 'Dinheiro' | 'Pix' | 'Debito' | 'Credito';

export const PAYMENT_METHODS: { value: PaymentMethod; label: string; icon: string }[] = [
  { value: 'Pix', label: 'Pix', icon: 'pix' },
  { value: 'Dinheiro', label: 'Dinheiro', icon: 'payments' },
  { value: 'Debito', label: 'Débito', icon: 'credit_card' },
  { value: 'Credito', label: 'Crédito', icon: 'credit_score' }
];

export const PAYMENT_LABEL: Record<PaymentMethod, string> = { Pix: 'Pix', Dinheiro: 'Dinheiro', Debito: 'Débito', Credito: 'Crédito' };

export interface SaleItem {
  productId: number | null;
  productName: string;
  variantId: number | null;
  variantLabel: string | null;
  quantity: number;
}

export interface Sale {
  id: number;
  paymentMethod: PaymentMethod;
  createdAt: string;
  createdBy: string | null;
  undoneAt: string | null;
  undoneBy: string | null;
  undoDeadline: string;
  canUndo: boolean;
  totalItems: number;
  items: SaleItem[];
}

/** Vendas de hoje, sem as desfeitas: totais do dia inteiro e as mais recentes. */
export interface TodaySales {
  date: string;
  count: number;
  pieces: number;
  yesterdayCount: number;
  yesterdayPieces: number;
  /** vendas por dia nos últimos 7 dias completos; nulo sem vendas antes de hoje */
  dailyAverage: number | null;
  latest: Sale[];
}

/** Resumo do Início (api/reports/home). Dinheiro (pagamentos e valor parado) só vem para o Dono. */
export interface HomeSummary {
  /** peças vendidas nos últimos 7 dias, com hoje */
  weekPieces: number;
  previousWeekPieces: number;
  weekSales: number;
  /** 7 dias, do mais antigo até hoje */
  week: { date: string; pieces: number }[];
  topSellers: { productId: number; name: string; category: string; imageUpdatedAt: string | null; pieces: number }[];
  staleCount: number;
  stalePieces: number;
  staleValue?: number;
  /** há mais tempo parado primeiro (até 50) */
  stale: HomeStale[];
  paymentsToday?: { method: PaymentMethod; sales: number; amount: number }[];
}

export interface HomeStale {
  productId: number;
  name: string;
  category: string;
  imageUpdatedAt: string | null;
  quantity: number;
  /** última venda ou, se nunca vendeu, o cadastro */
  since: string;
  neverSold: boolean;
  valueAtPrice?: number;
}

export interface NewSale {
  paymentMethod: PaymentMethod;
  items: { variantId: number; quantity: number }[];
}

/** Sugestão devolvida pela análise da foto (apenas sugestão; o usuário revisa antes de salvar). */
export interface ProductSuggestion {
  name: string;
  description?: string | null;
  category: string;
  gender?: string | null;
  color?: string | null;
}

/** Listas fechadas de vestuário (vêm do servidor, as mesmas usadas pela IA). */
export interface Taxonomy {
  genders: string[];
  types: string[];
  colors: string[];
}
