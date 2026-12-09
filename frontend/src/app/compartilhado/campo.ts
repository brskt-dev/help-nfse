import { Component, effect, inject, input, output, signal } from '@angular/core';
import { AbstractControl } from '@angular/forms';
import { MatIconModule } from '@angular/material/icon';
import { Observable, shareReplay, Subscription } from 'rxjs';
import { Api } from '../core/api';
import { Municipio } from '../core/modelos';

/**
 * Mensagem de erro abaixo do campo. Aparece depois que o campo foi tocado (ou depois de tentar salvar).
 * Com `erro`, mostra só aquele erro (útil para erros do grupo, como o do IBS/CBS).
 */
@Component({
  selector: 'app-erro-campo',
  template: `@if (visivel()) {<small class="erro-campo" role="alert">{{ mensagem() }}</small>}`,
})
export class ErroCampo {
  readonly controle = input.required<AbstractControl | null>();
  readonly mensagem = input.required<string>();
  readonly erro = input<string | null>(null);
  protected readonly visivel = signal(false);

  constructor() {
    effect((aoLimpar) => {
      const c = this.controle();
      const erro = this.erro();
      if (!c) {
        this.visivel.set(false);
        return;
      }
      const atualizar = () => this.visivel.set(c.touched && (erro ? c.hasError(erro) : c.invalid));
      atualizar();
      const s = c.events.subscribe(atualizar);
      aoLimpar(() => s.unsubscribe());
    });
  }
}

const cacheMunicipios = new Map<string, Observable<Municipio>>();

/** Mostra o nome do município ao lado do código IBGE digitado, para conferir. */
@Component({
  selector: 'app-municipio-ibge',
  imports: [MatIconModule],
  template: `@if (municipio(); as m) {
    @if (m.encontrado) {
      <small class="municipio-ibge"><mat-icon>check_circle</mat-icon>{{ m.nome }}/{{ m.uf }}</small>
    } @else {
      <small class="erro-campo">Código não encontrado na tabela do IBGE.</small>
    }
  }`,
})
export class MunicipioIbge {
  readonly controle = input.required<AbstractControl | null>();
  /** Emitido quando o código é encontrado (o endereço usa para preencher município e UF vazios). */
  readonly encontrado = output<Municipio>();
  protected readonly municipio = signal<Municipio | null>(null);
  private readonly api = inject(Api);

  constructor() {
    effect((aoLimpar) => {
      const c = this.controle();
      if (!c) return;
      let atual: string | null = null;
      let busca: Subscription | undefined;
      const verificar = () => {
        const codigo = String(c.value ?? '');
        if (codigo === atual) return;
        atual = codigo;
        busca?.unsubscribe();
        if (!/^\d{7}$/.test(codigo)) {
          this.municipio.set(null);
          return;
        }
        let req = cacheMunicipios.get(codigo);
        if (!req) {
          req = this.api.municipio(codigo).pipe(shareReplay(1));
          cacheMunicipios.set(codigo, req);
        }
        busca = req.subscribe({
          next: (m) => {
            this.municipio.set(m);
            if (m.encontrado) this.encontrado.emit(m);
          },
          error: () => {
            cacheMunicipios.delete(codigo);
            this.municipio.set(null);
          },
        });
      };
      verificar();
      const s = c.valueChanges.subscribe(verificar);
      aoLimpar(() => {
        s.unsubscribe();
        busca?.unsubscribe();
      });
    });
  }
}
