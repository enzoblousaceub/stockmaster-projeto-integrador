import { Component, computed, inject, signal } from '@angular/core';
import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { forkJoin, of, catchError } from 'rxjs';
import { MatIconModule } from '@angular/material/icon';
import { GarmentComponent } from '../../components/garment/garment';
import { ProductService } from '../../services/product.service';
import { AuthService } from '../../core/auth.service';
import { DashboardStats, HomeStale, HomeSummary, PAYMENT_LABEL, PAYMENT_METHODS, PaymentMethod, ProductForecast, Sale, SizeForecast, StockAlert, TodaySales, monogram, productImageUrl, variantText } from '../../models/product.model';

/** Tamanho acima do mínimo que, no ritmo de venda, acaba em até 14 dias (o limite é do servidor). */
interface EndingSoon { product: ProductForecast; size: SizeForecast; }

/** Uma barra do gráfico da semana. */
interface WeekBar { date: string; pieces: number; label: string; long: string; height: number; today: boolean; }

const DAY = 86_400_000;
/** Classe de cor de cada forma de pagamento (cores em styles.scss, --sm-pay-*). */
const PAY_KEY: Record<PaymentMethod, string> = { Pix: 'pix', Dinheiro: 'cash', Debito: 'debit', Credito: 'credit' };
/** "segunda-feira, 30/11" vira "Segunda-feira, 30/11" (o CSS capitalize faria "Segunda-Feira") */
const capitalize = (s: string) => s.charAt(0).toUpperCase() + s.slice(1);

/**
 * Início: o que fazer agora (atalhos), como está o movimento (só Dono: hoje e pagamentos), a semana,
 * o que repor já, o que vai acabar logo, o que mais vende e o que está parado.
 */
@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [RouterLink, MatIconModule, DecimalPipe, DatePipe, CurrencyPipe, GarmentComponent],
  templateUrl: './dashboard.html',
  styleUrl: './dashboard.scss'
})
export class DashboardComponent {
  private api = inject(ProductService);
  readonly auth = inject(AuthService);
  readonly paymentLabel = PAYMENT_LABEL;
  readonly variantText = variantText;
  readonly monogram = monogram;

  readonly state = signal<'loading' | 'error' | 'ready'>('loading');
  readonly stats = signal<DashboardStats | null>(null);
  readonly alerts = signal<StockAlert[]>([]);
  /** vendas de hoje somadas no servidor; nulo = perfil que não vende ou falha ao carregar */
  readonly todaySales = signal<TodaySales | null>(null);
  readonly showAllAlerts = signal(false);
  /** previsão por tamanho; nulo = não carregou */
  readonly forecast = signal<ProductForecast[] | null>(null);
  readonly showAllEnding = signal(false);
  /** semana, mais vendidos, parados e pagamentos; nulo = não carregou */
  readonly home = signal<HomeSummary | null>(null);
  readonly showAllStale = signal(false);
  /** barra tocada no gráfico (no celular não há "passar o mouse"); começa em hoje */
  readonly selectedDay = signal(6);

  readonly name = computed(() => {
    const local = (this.auth.user()?.email ?? '').split('@')[0].split(/[._-]/)[0];
    return local ? local[0].toUpperCase() + local.slice(1) : '';
  });
  readonly greeting = (() => {
    const h = new Date().getHours();
    return h < 12 ? 'Bom dia' : h < 18 ? 'Boa tarde' : 'Boa noite';
  })();
  readonly today = new Date();

  readonly outCount = computed(() => this.alerts().filter((a) => a.quantity === 0).length);
  readonly visibleAlerts = computed(() => (this.showAllAlerts() ? this.alerts() : this.alerts().slice(0, 6)));

  /** sem os que já estão em "Precisa repor"; os que acabam antes primeiro */
  readonly ending = computed<EndingSoon[]>(() =>
    (this.forecast() ?? [])
      .flatMap((product) => product.sizes.map((size) => ({ product, size })))
      .filter(({ size }) => size.needsReorder && size.quantity > size.minStock && size.daysToStockout !== null)
      .sort((a, b) => a.size.daysToStockout! - b.size.daysToStockout!));
  readonly visibleEnding = computed(() => (this.showAllEnding() ? this.ending() : this.ending().slice(0, 6)));

  readonly bars = computed<WeekBar[]>(() => {
    const week = this.home()?.week ?? [];
    const max = Math.max(1, ...week.map((d) => d.pieces));
    return week.map((d, i) => {
      const [y, m, day] = d.date.split('-').map(Number);
      const date = new Date(y, m - 1, day);
      const today = i === week.length - 1;
      const weekday = date.toLocaleDateString('pt-BR', { weekday: 'short' }).replace('.', '');
      return {
        date: d.date, pieces: d.pieces, today,
        label: today ? 'Hoje' : weekday,
        long: today ? 'Hoje' : capitalize(date.toLocaleDateString('pt-BR', { weekday: 'long', day: 'numeric', month: 'numeric' })),
        height: Math.round((d.pieces / max) * 100)
      };
    });
  });
  readonly selectedBar = computed(() => this.bars()[this.selectedDay()] ?? null);
  /** variação em % contra os 7 dias anteriores; nulo quando não há base para comparar */
  readonly weekChange = computed(() => {
    const h = this.home();
    if (!h || h.previousWeekPieces === 0) return null;
    return Math.round(((h.weekPieces - h.previousWeekPieces) / h.previousWeekPieces) * 100);
  });
  readonly payments = computed(() => {
    const list = this.home()?.paymentsToday;
    if (!list) return null;
    const icon = (m: PaymentMethod) => PAYMENT_METHODS.find((p) => p.value === m)?.icon ?? 'payments';
    const total = list.reduce((s, p) => s + p.amount, 0);
    return {
      total,
      items: list.map((p) => ({ ...p, icon: icon(p.method), key: PAY_KEY[p.method], share: total > 0 ? Math.round((p.amount / total) * 100) : 0 }))
    };
  });
  /** Vendas de hoje contra ontem (número de vendas); nulo sem dados. */
  readonly todayDiff = computed(() => {
    const t = this.todaySales();
    return t ? t.count - t.yesterdayCount : null;
  });
  readonly visibleStale = computed(() => {
    const list = this.home()?.stale ?? [];
    return this.showAllStale() ? list : list.slice(0, 5);
  });

  constructor() {
    this.load();
  }

  load(): void {
    this.state.set('loading');
    forkJoin({
      stats: this.api.getStats(),
      alerts: this.api.getAlerts(),
      // números de venda: só o Dono
      today: this.auth.isAdmin() ? this.api.getTodaySales().pipe(catchError(() => of(null))) : of(null),
      report: this.api.getReport(30).pipe(catchError(() => of(null))),
      home: this.api.getHome().pipe(catchError(() => of(null)))
    }).subscribe({
      next: ({ stats, alerts, today, report, home }) => {
        this.home.set(home);
        this.selectedDay.set(Math.max(0, (home?.week.length ?? 7) - 1));
        this.stats.set(stats);
        this.alerts.set(alerts);
        this.todaySales.set(today);
        this.forecast.set(report?.forecast ?? null);
        this.state.set('ready');
      },
      error: () => this.state.set('error')
    });
  }

  saleSub(s: Sale): string {
    const by = s.createdBy && s.createdBy !== 'seed' && s.createdBy !== this.auth.user()?.email ? `, por ${s.createdBy}` : '';
    return this.paymentLabel[s.paymentMethod] + by;
  }

  sizeText(label: string): string {
    const t = variantText(label);
    return t === 'Único' ? 'Tamanho único' : 'Tamanho ' + t;
  }

  /** "Hoje", "~1 dia", "~5 dias": curto, para o nome da peça caber no celular */
  endsText(s: SizeForecast): string {
    const d = Math.round(s.daysToStockout ?? 0);
    return d < 1 ? 'Hoje' : `~${d} ${d === 1 ? 'dia' : 'dias'}`;
  }

  endingImage(p: ProductForecast): string | null {
    return productImageUrl({ id: p.productId, imageUpdatedAt: p.imageUpdatedAt });
  }

  pieces(n: number): string {
    return n === 1 ? '1 peça' : `${n} peças`;
  }

  /** dias inteiros desde a data (para "parado há 40 dias") */
  daysSince(iso: string): number {
    return Math.max(0, Math.floor((Date.now() - Date.parse(iso)) / DAY));
  }

  staleSub(s: HomeStale): string {
    const d = this.daysSince(s.since);
    return s.neverSold ? `Nunca vendeu, cadastrada há ${d} dias` : `Última venda há ${d} dias`;
  }

  topImage(t: { productId: number; imageUpdatedAt: string | null }): string | null {
    return productImageUrl({ id: t.productId, imageUpdatedAt: t.imageUpdatedAt });
  }

  image(a: StockAlert): string | null {
    return productImageUrl({ id: a.productId, imageUpdatedAt: a.imageUpdatedAt });
  }
}
