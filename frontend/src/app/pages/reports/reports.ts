import { Component, computed, inject, signal } from '@angular/core';
import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { forkJoin } from 'rxjs';
import { MatIconModule } from '@angular/material/icon';
import { ProductService } from '../../services/product.service';
import { AuthService } from '../../core/auth.service';
import { MOVEMENT_LABEL, Movement, MovementType, ProductForecast, ReportSummary, SizeForecast, reorderText } from '../../models/product.model';

/** Relatórios de movimentação e previsão de ruptura/reposição (RF010/RF011). */
@Component({
  selector: 'app-reports',
  standalone: true,
  imports: [RouterLink, MatIconModule, CurrencyPipe, DatePipe, DecimalPipe],
  templateUrl: './reports.html',
  styleUrl: './reports.scss'
})
export class ReportsComponent {
  private products = inject(ProductService);
  readonly auth = inject(AuthService);

  readonly periods = [7, 30, 90];
  readonly days = signal(30);
  readonly state = signal<'loading' | 'error' | 'ready'>('loading');
  readonly report = signal<ReportSummary | null>(null);
  readonly recent = signal<Movement[]>([]);
  readonly label = MOVEMENT_LABEL;
  readonly reorderText = reorderText;

  /** Itens que precisam de compra, os que acabam antes primeiro. */
  readonly reorder = computed(() => (this.report()?.forecast ?? []).filter((f) => f.needsReorder));
  /** Itens com consumo e sem urgência (para mostrar a previsão de todos). */
  readonly watch = computed(() => (this.report()?.forecast ?? []).filter((f) => !f.needsReorder && f.avgDailySold > 0));
  readonly reorderCost = computed(() => this.reorder().reduce((s, f) => s + f.suggestedReorder * (f.cost ?? 0), 0));
  /** Barras do gráfico diário (altura relativa ao maior valor do período). */
  readonly bars = computed(() => {
    const daily = this.report()?.daily ?? [];
    const max = Math.max(1, ...daily.map((d) => Math.max(d.in, d.out)));
    return daily.map((d) => ({ ...d, inPct: (d.in / max) * 100, outPct: (d.out / max) * 100 }));
  });

  constructor() {
    this.load();
  }

  setDays(d: number): void {
    if (d === this.days()) return;
    this.days.set(d);
    this.load();
  }

  load(): void {
    this.state.set('loading');
    forkJoin({ report: this.products.getReport(this.days()), recent: this.products.getMovements({ limit: 15 }) }).subscribe({
      next: ({ report, recent }) => {
        this.report.set(report);
        this.recent.set(recent);
        this.state.set('ready');
      },
      error: () => this.state.set('error')
    });
  }

  /** Tamanhos do produto que precisam de compra. */
  missing(f: ProductForecast): SizeForecast[] {
    return f.sizes.filter((s) => s.needsReorder);
  }

  /** Quando o primeiro tamanho acaba: "esgotado", "2 esgotados", "~3 dias" ou "no mínimo". */
  endsIn(f: ProductForecast): string {
    const out = f.sizes.filter((s) => s.quantity === 0).length;
    if (f.quantity === 0) return 'esgotado';
    if (out > 0) return out === 1 ? '1 esgotado' : `${out} esgotados`;
    const days = this.missing(f).map((s) => s.daysToStockout).filter((d): d is number => d !== null);
    return days.length ? `~${Math.round(Math.min(...days))} dias` : 'no mínimo';
  }

  chipClass(type: MovementType): string {
    return type === 'Entrada' ? 'chip chip--in' : type === 'Saida' ? 'chip chip--out' : 'chip chip--adj';
  }

  /** Data (yyyy-MM-dd) sem conversão de fuso: o servidor já agrupou no horário de Brasília. */
  dayLabel(iso: string): string {
    const [, m, d] = iso.split('-');
    return `${d}/${m}`;
  }
}
