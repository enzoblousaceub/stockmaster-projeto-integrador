import { Component, OnInit, ChangeDetectorRef } from '@angular/core';
import { CommonModule } from '@angular/common';
import { AbstractControl, ReactiveFormsModule, FormBuilder, FormGroup, ValidationErrors, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterModule } from '@angular/router';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar, MatSnackBarModule } from '@angular/material/snack-bar';
import { ProductService } from '../../services/product.service';
import { parseProblem } from '../../core/api-error';
import { resizeToJpeg } from '../../core/image-resize';

/** Preço com no máximo 2 casas decimais. */
function twoDecimals(c: AbstractControl): ValidationErrors | null {
  const v = c.value;
  if (v === null || v === '' || typeof v !== 'number') return null;
  return Math.abs(v * 100 - Math.round(v * 100)) > 1e-6 ? { decimals: true } : null;
}

@Component({
  selector: 'app-product-form',
  standalone: true,
  imports: [
    CommonModule, ReactiveFormsModule, RouterModule,
    MatIconModule,
    MatInputModule, MatFormFieldModule, MatSelectModule,
    MatSnackBarModule
  ],
  templateUrl: './product-form.html',
  styleUrl: './product-form.scss'
})
export class ProductFormComponent implements OnInit {
  form!: FormGroup;
  isEditMode = false;
  productId: number | null = null;
  loading = false;
  categories: string[] = [];
  genders: string[] = [];
  colors: string[] = [];
  pageTitle = 'Novo produto';
  previewOpen = false;
  analyzing = false;
  aiFilled = new Set<string>();

  constructor(
    private fb: FormBuilder,
    private productService: ProductService,
    private route: ActivatedRoute,
    private router: Router,
    private snackBar: MatSnackBar,
    private cdr: ChangeDetectorRef
  ) {}

  /** "Masculino · Preto" para a pré-visualização. */
  get attrs(): string {
    const v = this.form?.value;
    return [v?.gender, v?.color].filter((x: string) => !!x).join(' · ');
  }

  ngOnInit(): void {
    this.form = this.fb.group({
      name: ['', [Validators.required, Validators.maxLength(200)]],
      description: ['', [Validators.maxLength(500)]],
      category: ['', [Validators.required, Validators.maxLength(100)]],
      gender: [''],
      color: ['', [Validators.maxLength(50)]],
      quantity: [0, [Validators.required, Validators.min(0), Validators.max(1000000)]],
      price: [0, [Validators.required, Validators.min(0), Validators.max(1000000), twoDecimals]],
      minStock: [0, [Validators.required, Validators.min(0), Validators.max(1000000)]]
    });

    this.loadCategories();

    const id = this.route.snapshot.paramMap.get('id');
    if (id) {
      this.isEditMode = true;
      this.productId = +id;
      this.pageTitle = 'Editar produto';
      this.loadProduct(this.productId);
    }
  }

  loadProduct(id: number): void {
    this.loading = true;
    this.productService.getProduct(id).subscribe({
      next: (product) => {
        this.form.patchValue({
          name: product.name,
          description: product.description || '',
          category: product.category,
          gender: product.gender ?? '',
          color: product.color ?? '',
          quantity: product.quantity,
          price: product.price,
          minStock: product.minStock
        });
        this.loading = false;
        this.cdr.markForCheck();
      },
      error: () => {
        this.snackBar.open('Produto não encontrado', 'Fechar', { duration: 3000 });
        this.loading = false;
        this.cdr.markForCheck();
        this.router.navigate(['/products']);
      }
    });
  }

  /** Categorias sugeridas = tipos da taxonomia + categorias já usadas no estoque (sem repetir). */
  loadCategories(): void {
    this.productService.getTaxonomy().subscribe({
      next: (t) => {
        this.genders = t.genders;
        this.colors = t.colors;
        this.mergeCategories(t.types);
      }
    });
    this.productService.getCategories().subscribe({
      next: (categories) => this.mergeCategories(categories)
    });
  }

  private mergeCategories(extra: string[]): void {
    const seen = new Set(this.categories.map(c => c.toLowerCase()));
    const merged = [...this.categories];
    for (const c of extra) if (!seen.has(c.toLowerCase())) { seen.add(c.toLowerCase()); merged.push(c); }
    this.categories = merged.sort((a, b) => a.localeCompare(b, 'pt-BR'));
    this.cdr.markForCheck();
  }

  /** Foto escolhida/tirada: reduz, envia para análise e preenche (só) nome, descrição e categoria. */
  async onPhotoSelected(event: Event): Promise<void> {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = ''; // permite escolher a mesma foto de novo
    if (!file) return;
    if (!file.type.startsWith('image/')) {
      this.snackBar.open('Escolha um arquivo de imagem.', 'Fechar', { duration: 4000 });
      return;
    }

    this.analyzing = true;
    this.cdr.markForCheck();
    try {
      const blob = await resizeToJpeg(file);
      this.productService.analyzeImage(blob).subscribe({
        next: s => {
          this.form.patchValue({
            name: s.name, description: s.description ?? '', category: s.category,
            gender: s.gender ?? '', color: s.color ?? ''
          });
          this.form.markAsDirty();
          this.aiFilled = new Set([
            'name', 'category',
            ...(s.description ? ['description'] : []),
            ...(s.gender ? ['gender'] : []),
            ...(s.color ? ['color'] : [])
          ]);
          this.analyzing = false;
          this.snackBar.open('Campos preenchidos pela foto. Revise antes de cadastrar.', 'Fechar', { duration: 5000 });
          this.cdr.markForCheck();
        },
        error: err => this.onAnalyzeError(err)
      });
    } catch {
      this.analyzing = false;
      this.snackBar.open('Não foi possível ler esta imagem. Tente outra foto.', 'Fechar', { duration: 4000 });
      this.cdr.markForCheck();
    }
  }

  private onAnalyzeError(err: unknown): void {
    const p = parseProblem(err);
    const msg =
      p.status === 503 ? 'O reconhecimento por foto não está disponível. Preencha manualmente.' :
      p.status === 422 ? 'Não consegui identificar o produto. Tente outra foto (boa luz, fundo limpo) ou preencha manualmente.' :
      p.status === 429 ? 'Limite de análises por foto atingido. Tente novamente mais tarde.' :
      p.status === 413 ? 'A imagem é muito grande.' :
      p.status === 415 ? 'Formato não suportado. Use JPEG, PNG ou WebP.' :
      p.code === 'network' ? 'Sem conexão com o servidor.' :
      'Falha ao analisar a foto. Preencha manualmente.';
    this.analyzing = false;
    this.snackBar.open(msg, 'Fechar', { duration: 6000 });
    this.cdr.markForCheck();
  }

  /** Remove a marca "sugerido por IA" assim que o usuário edita o campo. */
  clearAi(field: string): void {
    if (this.aiFilled.delete(field)) this.cdr.markForCheck();
  }

  onSubmit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.loading = true;
    const data = this.form.value;

    if (this.isEditMode && this.productId) {
      this.productService.updateProduct(this.productId, data).subscribe({
        next: () => {
          this.snackBar.open('Produto atualizado com sucesso', 'Fechar', { duration: 3000 });
          this.router.navigate(['/products']);
        },
        error: () => {
          this.snackBar.open('Falha ao atualizar produto', 'Fechar', { duration: 3000 });
          this.loading = false;
          this.cdr.markForCheck();
        }
      });
    } else {
      this.productService.createProduct(data).subscribe({
        next: () => {
          this.snackBar.open('Produto criado com sucesso', 'Fechar', { duration: 3000 });
          this.router.navigate(['/products']);
        },
        error: () => {
          this.snackBar.open('Falha ao criar produto', 'Fechar', { duration: 3000 });
          this.loading = false;
          this.cdr.markForCheck();
        }
      });
    }
  }
}
