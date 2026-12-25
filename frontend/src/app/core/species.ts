import { inject, Injectable, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { Api } from './api';
import { Species, SpeciesRequest } from './models';
import { Toast } from './toast';

/** Danh sách loài dùng chung cho cả app: màn Dựng cần tên/loài dễ nhầm theo speciesId, Kho cảnh cần tên
 * tiếng Anh để gợi ý từ khóa — tải một lần, không tải lại theo từng trang. */
@Injectable({ providedIn: 'root' })
export class SpeciesLibrary {
  private readonly api = inject(Api);
  private readonly toast = inject(Toast);

  readonly items = signal<Species[]>([]);
  readonly loaded = signal(false);

  byId(id: string | null): Species | undefined {
    return id ? this.items().find((x) => x.id === id) : undefined;
  }

  async load() {
    try {
      this.items.set(await firstValueFrom(this.api.species()));
      this.loaded.set(true);
    } catch {
      this.toast.show('Không mở được danh mục loài, bạn thử lại nhé');
    }
  }

  async add(request: SpeciesRequest): Promise<Species | null> {
    try {
      const species = await firstValueFrom(this.api.addSpecies(request));
      this.items.update((l) => [species, ...l]);
      return species;
    } catch {
      this.toast.show('Chưa thêm được loài, bạn thử lại nhé');
      return null;
    }
  }

  async save(id: string, request: SpeciesRequest): Promise<Species | null> {
    try {
      const species = await firstValueFrom(this.api.saveSpecies(id, request));
      this.items.update((l) => l.map((x) => (x.id === id ? species : x)));
      return species;
    } catch {
      this.toast.show('Chưa lưu được, bạn thử lại nhé');
      return null;
    }
  }

  async match(id: string): Promise<void> {
    try {
      const species = await firstValueFrom(this.api.matchSpecies(id));
      this.items.update((l) => l.map((x) => (x.id === id ? species : x)));
    } catch {
      this.toast.show('Chưa đối chiếu được với GBIF, bạn thử lại nhé');
    }
  }
}
