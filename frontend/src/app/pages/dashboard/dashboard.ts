import { Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { forkJoin, of, catchError } from 'rxjs';
import { MatIconModule } from '@angular/material/icon';
import { GarmentComponent } from '../../components/garment/garment';
import { ProductService } from '../../services/product.service';
import { AuthService } from '../../core/auth.service';
import { DashboardStats, PAYMENT_LABEL, ProductForecast, Sale, SizeForecast, StockAlert, TodaySales, monogram, productImageUrl, variantText } from '../../models/product.model';

/** Tamanho acima do mínimo que, no ritmo de venda, acaba em até 14 dias (o limite é do servidor). */
interface EndingSoon { product: ProductForecast; size: SizeForecast; }

/** Início: o que fazer agora (atalhos), como está o movimento (só Dono), o que repor já e o que vai acabar logo. */
@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [RouterLink, MatIconModule, DecimalPipe, DatePipe, GarmentComponent],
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
      report: this.api.getReport(30).pipe(catchError(() => of(null)))
    }).subscribe({
      next: ({ stats, alerts, today, report }) => {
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

  image(a: StockAlert): string | null {
    return productImageUrl({ id: a.productId, imageUpdatedAt: a.imageUpdatedAt });
  }
}
