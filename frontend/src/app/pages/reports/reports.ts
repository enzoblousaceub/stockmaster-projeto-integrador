import { Component, computed, inject, signal } from '@angular/core';
import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { forkJoin } from 'rxjs';
import { MatIconModule } from '@angular/material/icon';
import { ProductService } from '../../services/product.service';
import { AuthService } from '../../core/auth.service';
import { MonthlyReport, Movement, ProductForecast, ReportSummary, SizeForecast, isLoss, movementChip, reorderText } from '../../models/product.model';

const MONTHS = ['jan', 'fev', 'mar', 'abr', 'mai', 'jun', 'jul', 'ago', 'set', 'out', 'nov', 'dez'];
const BRL = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL', maximumFractionDigits: 0 });
const BRL_INT = new Intl.NumberFormat('pt-BR', { maximumFractionDigits: 0 });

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
  readonly movementChip = movementChip;
  readonly isLoss = isLoss;
  readonly reorderText = reorderText;

  /** Margem como % do valor vendido no período (nulo sem vendas com preço). */
  readonly marginShare = computed(() => {
    const r = this.report();
    return r?.marginEstimate != null && r.revenueEstimate > 0 ? (r.marginEstimate / r.revenueEstimate) * 100 : null;
  });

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

  /** Vendas por mês: não depende do período escolhido acima (carrega uma vez). */
  readonly monthly = signal<MonthlyReport | null>(null);
  readonly monthlyFailed = signal(false);
  readonly measure = signal<'revenue' | 'pieces'>('revenue');
  readonly monthNames = MONTHS;

  /** Últimos 12 meses (o atual por último), cada um com o mesmo mês do ano anterior. Altura relativa ao maior dos 24. */
  readonly monthBars = computed(() => {
    const mo = this.monthly();
    if (!mo || mo.months.length < 24) return [];
    const key = this.measure();
    const all = mo.months.map((m) => m[key]);
    const max = Math.max(1, ...all);
    return mo.months.slice(12).map((m, i) => {
      const prev = mo.months[i];
      const value = m[key];
      const before = prev[key];
      return {
        key: `${m.year}-${m.month}`,
        label: MONTHS[m.month - 1],
        year: m.year,
        showYear: i === 0 || m.month === 1,
        value,
        prev: before,
        pct: (value / max) * 100,
        prevPct: (before / max) * 100,
        partial: i === 11,
        change: before > 0 ? ((value - before) / before) * 100 : null
      };
    });
  });

  /** Ano até hoje x mesmo período do ano anterior, na medida escolhida. */
  readonly yearCompare = computed(() => {
    const mo = this.monthly();
    if (!mo) return null;
    const key = this.measure();
    const now = mo.yearToDate[key];
    const before = mo.previousYearToDate[key];
    const [year, m, d] = mo.today.split('-');
    return {
      year: +year,
      until: `${d}/${m}`,
      now,
      before,
      change: before > 0 ? ((now - before) / before) * 100 : null
    };
  });

  /** Mês em destaque no gráfico (índice nos últimos 12); começa no último mês fechado, que já tem comparação. */
  readonly selectedMonth = signal(10);
  readonly selectedBar = computed(() => this.monthBars()[this.selectedMonth()] ?? null);

  /** Melhor mês dos últimos 12 (rótulo direto no gráfico). */
  readonly bestMonth = computed(() => {
    const bars = this.monthBars().filter((b) => !b.partial);
    return bars.length ? bars.reduce((a, b) => (b.value > a.value ? b : a)).key : null;
  });

  constructor() {
    this.load();
    this.loadMonthly();
  }

  loadMonthly(): void {
    this.monthlyFailed.set(false);
    this.products.getMonthly().subscribe({
      next: (m) => this.monthly.set(m),
      error: () => this.monthlyFailed.set(true)
    });
  }

  /** Valor na medida escolhida: "R$ 61.540" ou "402 peças". */
  fmt(value: number, short = false): string {
    if (this.measure() === 'pieces') return short ? BRL_INT.format(value) : `${BRL_INT.format(value)} ${value === 1 ? 'peça' : 'peças'}`;
    if (short && value >= 1000) return `R$ ${BRL_INT.format(Math.round(value / 1000))} mil`;
    return BRL.format(value);
  }

  /** Variação em %: "+18%", "−4%" ou "estável". */
  pct(change: number | null): string {
    if (change === null) return '';
    const r = Math.round(change);
    return r === 0 ? 'estável' : `${r > 0 ? '+' : '−'}${Math.abs(r)}%`;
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

  /** Data (yyyy-MM-dd) sem conversão de fuso: o servidor já agrupou no horário de Brasília. */
  dayLabel(iso: string): string {
    const [, m, d] = iso.split('-');
    return `${d}/${m}`;
  }
}
